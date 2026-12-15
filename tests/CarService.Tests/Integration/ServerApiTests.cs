using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CarService.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CarService.Tests.Integration;

/// <summary>Серверная часть: вход по токену, проверка прав на сервере, основные операции через HTTP API.</summary>
[Collection("server-api")]
public class ServerApiTests
{
    private const string Password = "Secret123";

    private static WebApplicationFactory<Program> Start()
    {
        // У каждого теста своя база: сервер создаёт её при запуске.
        Environment.SetEnvironmentVariable("Database__Host", Environment.GetEnvironmentVariable("CARSERVICE_TEST_HOST") ?? "localhost");
        Environment.SetEnvironmentVariable("Database__Database", "carservice_srv_" + Guid.NewGuid().ToString("N")[..10]);
        return new WebApplicationFactory<Program>();
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string login, string password = Password)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(login, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<LoginResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.Token);
        return client;
    }

    private static async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var setup = await factory.CreateClient().PostAsJsonAsync("/api/setup/admin", new CreateUserRequest("admin", "Администратор Сервиса", Password, UserRole.Administrator));
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        return await LoginAsync(factory, "admin");
    }

    [Fact]
    public async Task Health_IsOpen_ProtectedEndpointsNeedToken()
    {
        await using var factory = Start();
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.False((await client.GetFromJsonAsync<SetupStatusDto>("/api/setup/status"))!.HasUsers);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/orders")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/parts")).StatusCode);
    }

    [Fact]
    public async Task FirstAdministrator_ThenLogin_WrongPasswordRejected()
    {
        await using var factory = Start();
        var admin = await AdminAsync(factory);
        var me = (await admin.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        Assert.Equal(UserRole.Administrator, me.Role);
        var second = await factory.CreateClient().PostAsJsonAsync("/api/setup/admin", new CreateUserRequest("admin2", "Второй Администратор", Password, UserRole.Administrator));
        Assert.NotEqual(HttpStatusCode.OK, second.StatusCode);
        var wrong = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "Wrong12345"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Customer_CreatedAndListedThroughServer()
    {
        await using var factory = Start();
        var admin = await AdminAsync(factory);
        var created = await admin.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("Петров Пётр", "+7 905 222-33-44", null));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var list = (await admin.GetFromJsonAsync<CustomerListItemDto[]>("/api/customers"))!;
        Assert.Single(list);
        var invalid = await admin.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("И", "123", null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        var error = (await invalid.Content.ReadFromJsonAsync<ApiErrorDto>())!;
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task Manager_CannotListUsers_BlockedManagerLosesAccess()
    {
        await using var factory = Start();
        var admin = await AdminAsync(factory);
        var created = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("manager", "Менеджер Сервиса", Password, UserRole.Manager));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var managerUser = (await created.Content.ReadFromJsonAsync<UserDto>())!;
        var manager = await LoginAsync(factory, "manager");
        Assert.Empty((await manager.GetFromJsonAsync<UserDto[]>("/api/users"))!);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/customers")).StatusCode);
        var block = await admin.PostAsJsonAsync($"/api/users/{managerUser.Id}/active", new SetActiveRequest(false));
        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await manager.GetAsync("/api/customers")).StatusCode);
    }

    [Fact]
    public async Task Logout_InvalidatesToken()
    {
        await using var factory = Start();
        var admin = await AdminAsync(factory);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/dashboard")).StatusCode);
    }
}
