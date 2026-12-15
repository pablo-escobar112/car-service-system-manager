using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CarService.Contracts;
using CarService.Modules.Common;

namespace CarService.App.Infrastructure.Server;

/// <summary>
/// Клиент HTTP API сервера автосервиса. Настольное приложение не подключается к PostgreSQL:
/// все операции выполняет сервер, клиент передаёт токен сессии в заголовке Authorization.
/// </summary>
public sealed class ServerClient
{
    public const string ServerUnavailable = "server_unavailable";
    public const string ServerUnavailableMessage = "Не удаётся подключиться к серверу автосервиса. Проверьте, что сервер запущен и адрес Server:Url в appsettings.json указан верно.";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient http;

    public ServerClient(string baseUrl)
    {
        http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.Trim().TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public string? Token { get; set; }

    public async Task<T> GetAsync<T>(string path, CancellationToken ct)
    {
        var result = await SendAsync<T>(HttpMethod.Get, path, null, ct);
        if (!result.IsSuccess || result.Value is null)
            throw new InvalidOperationException(result.Error?.Message ?? "Сервер вернул пустой ответ.");
        return result.Value;
    }

    public async Task<OperationResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var response = await RawAsync(method, path, body, ct);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ReadErrorAsync(response, ct);
                return OperationResult<T>.Fail(error.ErrorCode, error.Message);
            }
            var value = await response.Content.ReadFromJsonAsync<T>(Json, ct);
            return value is null
                ? OperationResult<T>.Fail(ServerUnavailable, "Сервер вернул пустой ответ.")
                : OperationResult<T>.Ok(value);
        }
        catch (Exception exception) when (IsTransport(exception, ct))
        {
            return OperationResult<T>.Fail(ServerUnavailable, ServerUnavailableMessage);
        }
    }

    public async Task<OperationResult> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var response = await RawAsync(method, path, body, ct);
            if (response.IsSuccessStatusCode)
                return OperationResult.Ok();
            var error = await ReadErrorAsync(response, ct);
            return OperationResult.Fail(error.ErrorCode, error.Message);
        }
        catch (Exception exception) when (IsTransport(exception, ct))
        {
            return OperationResult.Fail(ServerUnavailable, ServerUnavailableMessage);
        }
    }

    public async Task LogoutAsync(string token)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request);
        }
        catch (Exception)
        {
            // сессия на клиенте уже сброшена; на сервере она истечёт сама
        }
    }

    public static string Query(params (string Name, object? Value)[] items)
    {
        var text = new StringBuilder();
        foreach (var (name, value) in items)
        {
            if (value is null || value is string { Length: 0 })
                continue;
            var formatted = value switch
            {
                DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                bool flag => flag ? "true" : "false",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? ""
            };
            text.Append(text.Length == 0 ? '?' : '&').Append(name).Append('=').Append(Uri.EscapeDataString(formatted));
        }
        return text.ToString();
    }

    private async Task<HttpResponseMessage> RawAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrEmpty(Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        return await http.SendAsync(request, ct);
    }

    private static async Task<ApiErrorDto> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiErrorDto>(Json, ct);
            if (error is not null && !string.IsNullOrEmpty(error.ErrorCode))
                return error;
        }
        catch (Exception)
        {
            // тело ответа не в формате ApiErrorDto
        }
        return response.StatusCode == HttpStatusCode.Unauthorized
            ? new ApiErrorDto(ErrorCodes.Unauthorized, "Требуется вход в систему.")
            : new ApiErrorDto(ServerUnavailable, "Сервер вернул ошибку " + (int)response.StatusCode + ".");
    }

    private static bool IsTransport(Exception exception, CancellationToken ct) =>
        exception is HttpRequestException || (exception is TaskCanceledException && !ct.IsCancellationRequested);
}
