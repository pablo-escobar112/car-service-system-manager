using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Auth;

public interface IAuthService
{
    Task<bool> HasUsersAsync(CancellationToken cancellationToken);
    Task<OperationResult<UserDto>> RegisterFirstAdministratorAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<OperationResult<UserDto>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
    void Logout();
}

public sealed class AuthService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<AuthService> logger) : IAuthService
{
    public const int MinPasswordLength = 8;

    public async Task<bool> HasUsersAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Users.AnyAsync(cancellationToken);
    }

    public async Task<OperationResult<UserDto>> RegisterFirstAdministratorAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.Forbidden, "Администратор уже создан");
        }

        var validation = UserValidation.Check(request);
        if (validation is not null)
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Login = Text.Clean(request.Login).ToLowerInvariant(),
            FullName = Text.Clean(request.FullName),
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = UserRole.Administrator,
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Создан первый администратор {Login}", user.Login);
        var dto = UserMapper.ToDto(user);
        session.SignIn(dto);
        return OperationResult<UserDto>.Ok(dto);
    }

    public async Task<OperationResult<UserDto>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var login = Text.Clean(request.Login).ToLowerInvariant();
        if (login.Length == 0 || string.IsNullOrEmpty(request.Password))
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.ValidationFailed, "Введите логин и пароль");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Login == login, cancellationToken);

        if (user is null || !user.IsActive || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Неудачная попытка входа, логин {Login}", login);
            return OperationResult<UserDto>.Fail(ErrorCodes.InvalidCredentials, "Неверный логин или пароль");
        }

        var dto = UserMapper.ToDto(user);
        session.SignIn(dto);
        logger.LogInformation("Вход выполнен, пользователь {Login}, роль {Role}", user.Login, user.Role);
        return OperationResult<UserDto>.Ok(dto);
    }

    public void Logout()
    {
        if (session.CurrentUser is not null)
        {
            logger.LogInformation("Выход, пользователь {Login}", session.CurrentUser.Login);
        }

        session.SignOut();
    }
}
