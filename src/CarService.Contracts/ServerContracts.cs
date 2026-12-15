namespace CarService.Contracts;

// Запросы и ответы HTTP API сервера, общие для сервера и клиента.
public sealed record LoginResponseDto(string Token, UserDto User);

public sealed record SetupStatusDto(bool HasUsers);

public sealed record SetActiveRequest(bool IsActive);
