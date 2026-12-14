using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Orders;

public interface IServiceOrderService
{
    Task<IReadOnlyList<ServiceOrderListItemDto>> ListAsync(OrderFilter filter, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> CreateAsync(CreateServiceOrderRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> ChangeStatusAsync(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> AddWorkAsync(Guid id, AddWorkItemRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> UpdateWorkAsync(Guid id, Guid workId, AddWorkItemRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> RemoveWorkAsync(Guid id, Guid workId, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> AddPartAsync(Guid id, AddPartToOrderRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> RemovePartAsync(Guid id, Guid orderPartId, CancellationToken cancellationToken);
}

/// <summary>
/// Правила заказа: запись заказа блокируется (SELECT ... FOR UPDATE) на всё время изменения статуса или состава,
/// порядок блокировок всегда одинаковый: заказ, потом запчасти (по возрастанию Id). Работы и запчасти можно
/// менять только в статусах «Создан» и «В работе». Добавление работы в заказ означает регистрацию выполненной работы.
/// </summary>
public sealed class ServiceOrderService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<ServiceOrderService> logger) : IServiceOrderService
{
    private const string LockOrderSql = """SELECT "Id" FROM orders WHERE "Id" = {0} FOR UPDATE""";
    private const string LockPartSql = """SELECT "Id" FROM parts WHERE "Id" = {0} FOR UPDATE""";
    private const string LockVehicleSql = """SELECT "Id" FROM vehicles WHERE "Id" = {0} FOR UPDATE""";
    private const string ConflictMessage = "Данные изменены другим пользователем, обновите заказ и повторите действие";

    public async Task<IReadOnlyList<ServiceOrderListItemDto>> ListAsync(OrderFilter filter, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return [];
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Orders.AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Vehicle)
            .Include(o => o.Works)
            .Include(o => o.Parts)
            .AsQueryable();

        if (filter.Status is not null)
        {
            query = query.Where(o => o.Status == filter.Status);
        }

        var term = Text.Clean(filter.Search).ToLowerInvariant();
        if (term.Length > 0)
        {
            var plateTerm = Text.NormalizePlate(filter.Search).ToLowerInvariant();
            query = query.Where(o => o.Customer.FullName.ToLower().Contains(term)
                || o.Vehicle.RegistrationNumber.ToLower().Contains(plateTerm)
                || o.Vehicle.Make.ToLower().Contains(term)
                || o.Vehicle.Model.ToLower().Contains(term)
                || o.Number.ToString().Contains(term));
        }

        var orders = await query.OrderByDescending(o => o.Number).ToListAsync(cancellationToken);
        return orders.Select(OrderMapper.ToListItem).ToList();
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, false, cancellationToken);
        return order is null
            ? OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден")
            : OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> CreateAsync(CreateServiceOrderRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        var problem = Text.Clean(request.ProblemDescription);
        if (problem.Length < 3 || problem.Length > 1000)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Опишите неисправность: от 3 до 1000 символов");
        }

        if (request.CreatedAt > DateOnly.FromDateTime(DateTime.Today))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Дата заказа не может быть в будущем");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Блокировка автомобиля: владелец не может смениться, пока оформляется заказ.
        await db.Database.ExecuteSqlRawAsync(LockVehicleSql, new object[] { request.VehicleId }, cancellationToken);
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == request.VehicleId, cancellationToken);
        if (vehicle is null || !await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Клиент или автомобиль не найден");
        }

        if (vehicle.CustomerId != request.CustomerId)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.VehicleOwnerMismatch, "Автомобиль принадлежит другому клиенту");
        }

        var order = new ServiceOrder
        {
            Id = Guid.NewGuid(),
            CustomerId = request.CustomerId,
            VehicleId = request.VehicleId,
            ProblemDescription = problem,
            Status = OrderStatus.Created,
            CreatedAt = request.CreatedAt,
            CreatedByUserId = session.CurrentUser?.Id
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Заказ {OrderNumber} создан, клиент {CustomerId}, автомобиль {VehicleId}, автор {Actor}", order.Number, order.CustomerId, order.VehicleId, session.CurrentUser?.Login);
        return await GetAsync(order.Id, cancellationToken);
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> ChangeStatusAsync(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        if (!Enum.TryParse<OrderStatus>(request.Status, true, out var target) || !Enum.IsDefined(target))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Неизвестный статус заказа");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(LockOrderSql, new object[] { id }, cancellationToken);

        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден");
        }

        if (!OrderStatusRules.CanChange(order.Status, target))
        {
            logger.LogWarning("Заказ {OrderNumber}: переход {From} -> {To} отклонён", order.Number, order.Status, target);
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.InvalidTransition, "Такой переход статуса недопустим");
        }

        if (target is OrderStatus.Completed or OrderStatus.Issued && order.Works.Count == 0)
        {
            var action = target == OrderStatus.Completed ? "завершить" : "выдать";
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, $"Нельзя {action} заказ без выполненных работ");
        }

        var previous = order.Status;

        if (target == OrderStatus.Cancelled && order.Parts.Count > 0)
        {
            // Запчасти были только зарезервированы: при отмене они один раз возвращаются на склад и удаляются из состава.
            foreach (var partId in order.Parts.Select(p => p.PartId).Distinct().Order())
            {
                await db.Database.ExecuteSqlRawAsync(LockPartSql, new object[] { partId }, cancellationToken);
            }

            foreach (var part in order.Parts.Select(p => p.Part).Distinct())
            {
                await db.Entry(part).ReloadAsync(cancellationToken);
            }

            foreach (var line in order.Parts.ToList())
            {
                line.Part.Stock += line.Quantity;
                db.OrderParts.Remove(line);
            }

            order.Parts.Clear();
        }

        order.Status = target;
        if (OrderStatusRules.IsClosed(target))
        {
            order.ClosedAt = DateOnly.FromDateTime(DateTime.Today);
        }

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: статус {From} -> {To}, автор {Actor}", order.Number, previous, target, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> AddWorkAsync(Guid id, AddWorkItemRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        var validation = ValidateWork(request);
        if (validation is not null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (order, failure) = await LockEditableAsync(db, id, cancellationToken);
        if (failure is not null || order is null)
        {
            return failure!;
        }

        var work = new WorkItem
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Name = Text.Clean(request.Name),
            Description = Text.CleanOrNull(request.Description),
            Price = Text.RoundMoney(request.Price)
        };
        db.WorkItems.Add(work);

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: зарегистрирована работа {WorkName}, автор {Actor}", order.Number, work.Name, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> UpdateWorkAsync(Guid id, Guid workId, AddWorkItemRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        var validation = ValidateWork(request);
        if (validation is not null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (order, failure) = await LockEditableAsync(db, id, cancellationToken);
        if (failure is not null || order is null)
        {
            return failure!;
        }

        var work = order.Works.FirstOrDefault(w => w.Id == workId);
        if (work is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Работа не найдена");
        }

        work.Name = Text.Clean(request.Name);
        work.Description = Text.CleanOrNull(request.Description);
        work.Price = Text.RoundMoney(request.Price);

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: изменена работа {WorkId}, автор {Actor}", order.Number, workId, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> RemoveWorkAsync(Guid id, Guid workId, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (order, failure) = await LockEditableAsync(db, id, cancellationToken);
        if (failure is not null || order is null)
        {
            return failure!;
        }

        var work = order.Works.FirstOrDefault(w => w.Id == workId);
        if (work is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Работа не найдена");
        }

        order.Works.Remove(work);
        db.WorkItems.Remove(work);

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: удалена работа {WorkId}, автор {Actor}", order.Number, workId, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> AddPartAsync(Guid id, AddPartToOrderRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        if (request.Quantity <= 0 || request.Quantity > Text.MaxQuantity)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, $"Количество: от 1 до {Text.MaxQuantity}");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (order, failure) = await LockEditableAsync(db, id, cancellationToken);
        if (failure is not null || order is null)
        {
            return failure!;
        }

        await db.Database.ExecuteSqlRawAsync(LockPartSql, new object[] { request.PartId }, cancellationToken);
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == request.PartId, cancellationToken);
        if (part is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        await db.Entry(part).ReloadAsync(cancellationToken);
        if (part.Stock < request.Quantity)
        {
            logger.LogWarning("Заказ {OrderNumber}: запчасти {Article} не хватает, на складе {Stock}, нужно {Quantity}", order.Number, part.Article, part.Stock, request.Quantity);
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotEnoughStock, $"На складе только {part.Stock} шт.");
        }

        // Цена берётся из каталога, запчасть резервируется на складе сразу при добавлении.
        part.Stock -= request.Quantity;
        var line = new OrderPart
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            PartId = part.Id,
            Part = part,
            Quantity = request.Quantity,
            UnitPrice = part.Price
        };
        db.OrderParts.Add(line);

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: добавлена запчасть {Article} x {Quantity}, остаток {Stock}, автор {Actor}", order.Number, part.Article, request.Quantity, part.Stock, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> RemovePartAsync(Guid id, Guid orderPartId, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<ServiceOrderDetailsDto>();
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (order, failure) = await LockEditableAsync(db, id, cancellationToken);
        if (failure is not null || order is null)
        {
            return failure!;
        }

        var line = order.Parts.FirstOrDefault(p => p.Id == orderPartId);
        if (line is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Запчасть в заказе не найдена");
        }

        await db.Database.ExecuteSqlRawAsync(LockPartSql, new object[] { line.PartId }, cancellationToken);
        await db.Entry(line.Part).ReloadAsync(cancellationToken);

        line.Part.Stock += line.Quantity;
        order.Parts.Remove(line);
        db.OrderParts.Remove(line);

        if (!await TrySaveAsync(db, transaction, order.Number, cancellationToken))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, ConflictMessage);
        }

        logger.LogInformation("Заказ {OrderNumber}: запчасть {Article} возвращена на склад, автор {Actor}", order.Number, line.Part.Article, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    private static string? ValidateWork(AddWorkItemRequest request)
    {
        var name = Text.Clean(request.Name);
        if (name.Length == 0 || name.Length > 128)
        {
            return "Название работы: от 1 до 128 символов";
        }

        if (Text.Clean(request.Description).Length > 500)
        {
            return "Описание работы не должно превышать 500 символов";
        }

        if (request.Price < 0 || request.Price > Text.MaxMoney)
        {
            return "Стоимость работы: от 0 до 1 000 000";
        }

        return null;
    }

    /// <summary>Блокирует заказ и проверяет, что его состав ещё можно менять.</summary>
    private static async Task<(ServiceOrder? Order, OperationResult<ServiceOrderDetailsDto>? Failure)> LockEditableAsync(
        CarServiceDbContext db, Guid id, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(LockOrderSql, new object[] { id }, cancellationToken);
        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return (null, OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден"));
        }

        if (OrderStatusRules.IsClosed(order.Status))
        {
            return (null, OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderClosed, "Заказ закрыт, изменять состав нельзя"));
        }

        if (!OrderStatusRules.IsEditable(order.Status))
        {
            return (null, OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderLocked, "Заказ готов к выдаче, изменять состав нельзя"));
        }

        return (order, null);
    }

    private static Task<ServiceOrder?> LoadAsync(CarServiceDbContext db, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Vehicle)
            .Include(o => o.Works)
            .Include(o => o.Parts).ThenInclude(p => p.Part)
            .AsSplitQuery();

        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    private async Task<bool> TrySaveAsync(CarServiceDbContext db, IDbContextTransaction transaction, int orderNumber, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            logger.LogWarning(exception, "Заказ {OrderNumber}: конфликт параллельного изменения", orderNumber);
            return false;
        }
    }
}
