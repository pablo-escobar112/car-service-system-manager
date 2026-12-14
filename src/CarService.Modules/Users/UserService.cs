using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Users;

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken);
    Task<OperationResult<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<OperationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken);
}

public sealed class UserService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<UserService> logger) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken)
    {
        if (!session.IsAdministrator)
        {
            return Array.Empty<UserDto>();
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var users = await db.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync(cancellationToken);
        return users.Select(UserMapper.ToDto).ToList();
    }

    public async Task<OperationResult<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<UserDto>();
        }

        if (!session.IsAdministrator)
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.Forbidden, "Создавать пользователей может только администратор");
        }

        var validation = UserValidation.Check(request);
        if (validation is not null)
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        var login = Text.Clean(request.Login).ToLowerInvariant();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.Users.AnyAsync(u => u.Login == login, cancellationToken))
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.Conflict, "Пользователь с таким логином уже есть");
        }

        var user = new UserAccount
        {
            Id = Guid.NewGuid(),
            Login = login,
            FullName = Text.Clean(request.FullName),
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = request.Role,
            IsActive = true
        };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return OperationResult<UserDto>.Fail(ErrorCodes.Conflict, "Пользователь с таким логином уже есть");
        }

        logger.LogInformation("Пользователь {Login} создан, роль {Role}, автор {Actor}", user.Login, user.Role, session.CurrentUser?.Login);
        return OperationResult<UserDto>.Ok(UserMapper.ToDto(user));
    }

    public async Task<OperationResult> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn();
        }

        if (!session.IsAdministrator)
        {
            return OperationResult.Fail(ErrorCodes.Forbidden, "Менять доступ может только администратор");
        }

        if (session.CurrentUser?.Id == userId && !isActive)
        {
            return OperationResult.Fail(ErrorCodes.ValidationFailed, "Нельзя отключить собственную учётную запись");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return OperationResult.Fail(ErrorCodes.NotFound, "Пользователь не найден");
        }

        user.IsActive = isActive;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Пользователь {Login}: активность {IsActive}, автор {Actor}", user.Login, isActive, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }
}
