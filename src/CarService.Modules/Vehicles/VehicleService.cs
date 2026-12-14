using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Vehicles;

public interface IVehicleService
{
    Task<IReadOnlyList<VehicleListItemDto>> ListAsync(Guid? customerId, string? search, CancellationToken cancellationToken);
    Task<OperationResult<VehicleDto>> CreateAsync(SaveVehicleRequest request, CancellationToken cancellationToken);
    Task<OperationResult<VehicleDto>> UpdateAsync(Guid id, SaveVehicleRequest request, CancellationToken cancellationToken);
    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Правило целостности: владельца автомобиля можно сменить только если по нему нет ни одного заказа.
/// Проверка и смена выполняются под блокировкой записи автомобиля, так же как и оформление заказа.
/// </summary>
public sealed class VehicleService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<VehicleService> logger) : IVehicleService
{
    private const string LockVehicleSql = """SELECT "Id" FROM vehicles WHERE "Id" = {0} FOR UPDATE""";
    private const string PlateTakenMessage = "Автомобиль с таким госномером уже зарегистрирован";

    public async Task<IReadOnlyList<VehicleListItemDto>> ListAsync(Guid? customerId, string? search, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return [];
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Vehicles.AsNoTracking();

        if (customerId is not null)
        {
            query = query.Where(v => v.CustomerId == customerId);
        }

        var term = Text.Clean(search).ToLowerInvariant();
        if (term.Length > 0)
        {
            var plateTerm = Text.NormalizePlate(search).ToLowerInvariant();
            query = query.Where(v => v.Make.ToLower().Contains(term)
                || v.Model.ToLower().Contains(term)
                || v.RegistrationNumber.ToLower().Contains(plateTerm)
                || v.Customer.FullName.ToLower().Contains(term));
        }

        return await query
            .OrderBy(v => v.Make).ThenBy(v => v.Model)
            .Select(v => new VehicleListItemDto(v.Id, v.CustomerId, v.Customer.FullName, v.Make, v.Model, v.RegistrationNumber, v.Year))
            .ToListAsync(cancellationToken);
    }

    public async Task<OperationResult<VehicleDto>> CreateAsync(SaveVehicleRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<VehicleDto>();
        }

        var validation = Validate(request);
        if (validation is not null)
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.NotFound, "Клиент не найден");
        }

        var plate = Text.NormalizePlate(request.RegistrationNumber);
        if (await db.Vehicles.AnyAsync(v => v.RegistrationNumber == plate, cancellationToken))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.Conflict, PlateTakenMessage);
        }

        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            Make = Text.Clean(request.Make),
            Model = Text.Clean(request.Model),
            RegistrationNumber = plate,
            Year = request.Year
        };
        db.Vehicles.Add(vehicle);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbErrors.IsUniqueViolation(exception))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.Conflict, PlateTakenMessage);
        }

        logger.LogInformation("Автомобиль {VehicleId} {Plate} добавлен клиенту {CustomerId}, автор {Actor}", vehicle.Id, plate, vehicle.CustomerId, session.CurrentUser?.Login);
        return OperationResult<VehicleDto>.Ok(ToDto(vehicle));
    }

    public async Task<OperationResult<VehicleDto>> UpdateAsync(Guid id, SaveVehicleRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<VehicleDto>();
        }

        var validation = Validate(request);
        if (validation is not null)
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(LockVehicleSql, new object[] { id }, cancellationToken);

        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        if (vehicle is null)
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.NotFound, "Автомобиль не найден");
        }

        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.NotFound, "Клиент не найден");
        }

        if (vehicle.CustomerId != request.CustomerId && await db.Orders.AnyAsync(o => o.VehicleId == id, cancellationToken))
        {
            logger.LogWarning("Автомобиль {VehicleId}: смена владельца отклонена, есть заказы", id);
            return OperationResult<VehicleDto>.Fail(ErrorCodes.HasDependencies, "По автомобилю есть заказы, сменить владельца нельзя");
        }

        var plate = Text.NormalizePlate(request.RegistrationNumber);
        if (await db.Vehicles.AnyAsync(v => v.RegistrationNumber == plate && v.Id != id, cancellationToken))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.Conflict, PlateTakenMessage);
        }

        vehicle.CustomerId = request.CustomerId;
        vehicle.Make = Text.Clean(request.Make);
        vehicle.Model = Text.Clean(request.Model);
        vehicle.RegistrationNumber = plate;
        vehicle.Year = request.Year;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbErrors.IsUniqueViolation(exception))
        {
            return OperationResult<VehicleDto>.Fail(ErrorCodes.Conflict, PlateTakenMessage);
        }

        logger.LogInformation("Автомобиль {VehicleId} изменён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult<VehicleDto>.Ok(ToDto(vehicle));
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn();
        }

        if (!session.IsAdministrator)
        {
            return OperationResult.Fail(ErrorCodes.Forbidden, "Удалять автомобили может только администратор");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        if (vehicle is null)
        {
            return OperationResult.Fail(ErrorCodes.NotFound, "Автомобиль не найден");
        }

        if (await db.Orders.AnyAsync(o => o.VehicleId == id, cancellationToken))
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "По автомобилю есть заказы, удаление невозможно");
        }

        db.Vehicles.Remove(vehicle);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbErrors.IsForeignKeyViolation(exception))
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "По автомобилю есть заказы, удаление невозможно");
        }

        logger.LogInformation("Автомобиль {VehicleId} удалён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }

    private static string? Validate(SaveVehicleRequest request)
    {
        var make = Text.Clean(request.Make);
        var model = Text.Clean(request.Model);
        if (make.Length == 0 || model.Length == 0)
        {
            return "Укажите марку и модель";
        }

        if (make.Length > 64 || model.Length > 64)
        {
            return "Марка и модель: не более 64 символов";
        }

        if (!Text.IsValidPlate(Text.NormalizePlate(request.RegistrationNumber)))
        {
            return "Госномер: буква, 3 цифры, 2 буквы и код региона, например А123ВС77";
        }

        if (request.Year is not null && (request.Year < 1950 || request.Year > DateTime.Today.Year + 1))
        {
            return "Год выпуска указан неверно";
        }

        return null;
    }

    private static VehicleDto ToDto(Vehicle vehicle) =>
        new(vehicle.Id, vehicle.CustomerId, vehicle.Make, vehicle.Model, vehicle.RegistrationNumber, vehicle.Year);
}
