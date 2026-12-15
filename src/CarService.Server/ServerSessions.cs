using System.Collections.Concurrent;
using System.Security.Cryptography;
using CarService.Contracts;

namespace CarService.Server;

/// <summary>
/// Сессии сотрудников на сервере. После входа выдаётся случайный токен (256 бит), клиент передаёт его
/// в заголовке Authorization: Bearer. Активность учётной записи проверяется по базе на каждом запросе.
/// </summary>
public sealed class ServerSessions
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private readonly ConcurrentDictionary<string, Entry> items = new();

    public string Open(UserDto user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        items[token] = new Entry(user, DateTimeOffset.UtcNow + Lifetime);
        return token;
    }

    public UserDto? Find(string token)
    {
        if (!items.TryGetValue(token, out var entry))
            return null;
        if (entry.Expires > DateTimeOffset.UtcNow)
            return entry.User;
        items.TryRemove(token, out _);
        return null;
    }

    public void Close(string token) => items.TryRemove(token, out _);

    public void CloseAll(Guid userId)
    {
        foreach (var pair in items)
            if (pair.Value.User.Id == userId)
                items.TryRemove(pair.Key, out _);
    }

    private sealed record Entry(UserDto User, DateTimeOffset Expires);
}
