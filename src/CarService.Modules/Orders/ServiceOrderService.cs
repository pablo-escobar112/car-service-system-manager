using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Orders;

public interface IServiceOrderService
{
    Task<IReadOnlyList<ServiceOrderListItemDto>> ListAsync(OrderFilter filter, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> CreateAsync(CreateServiceOrderRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> ChangeStatusAsync(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> AddWorkAsync(Guid id, AddWorkItemRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> RemoveWorkAsync(Guid id, Guid workId, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> AddPartAsync(Guid id, AddPartToOrderRequest request, CancellationToken cancellationToken);
    Task<OperationResult<ServiceOrderDetailsDto>> RemovePartAsync(Guid id, Guid orderPartId, CancellationToken cancellationToken);
}

public sealed class ServiceOrderService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<ServiceOrderService> logger) : IServiceOrderService
{
    public async Task<IReadOnlyList<ServiceOrderListItemDto>> ListAsync(OrderFilter filter, CancellationToken cancellationToken)
    {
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
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, false, cancellationToken);
        return order is null
            ? OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден")
            : OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> CreateAsync(CreateServiceOrderRequest request, CancellationToken cancellationToken)
    {
        var problem = Text.Clean(request.ProblemDescription);
        if (problem.Length < 3)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Опишите неисправность");
        }

        if (request.CreatedAt > DateOnly.FromDateTime(DateTime.Today))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Дата заказа не может быть в будущем");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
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

        logger.LogInformation("Заказ {OrderNumber} создан, клиент {CustomerId}, автомобиль {VehicleId}, автор {Actor}", order.Number, order.CustomerId, order.VehicleId, session.CurrentUser?.Login);
        return await GetAsync(order.Id, cancellationToken);
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> ChangeStatusAsync(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<OrderStatus>(request.Status, true, out var target) || !Enum.IsDefined(target))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Неизвестный статус заказа");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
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

        if (target == OrderStatus.Completed && order.Works.Count == 0)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Нельзя завершить заказ без выполненных работ");
        }

        var previous = order.Status;
        order.Status = target;

        if (OrderStatusRules.IsClosed(target))
        {
            order.ClosedAt = DateOnly.FromDateTime(DateTime.Today);
        }

        if (target == OrderStatus.Cancelled)
        {
            foreach (var line in order.Parts)
            {
                line.Part.Stock += line.Quantity;
            }
        }

        var saved = await TrySaveAsync(db, order.Number, cancellationToken);
        if (!saved)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, "Данные изменены другим пользователем, повторите действие");
        }

        logger.LogInformation("Заказ {OrderNumber}: статус {From} -> {To}, автор {Actor}", order.Number, previous, target, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> AddWorkAsync(Guid id, AddWorkItemRequest request, CancellationToken cancellationToken)
    {
        var name = Text.Clean(request.Name);
        if (name.Length == 0)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Укажите название работы");
        }

        if (request.Price < 0)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Цена работы не может быть отрицательной");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден");
        }

        if (OrderStatusRules.IsClosed(order.Status))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderClosed, "Заказ закрыт, изменять состав нельзя");
        }

        var work = new WorkItem
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Name = name,
            Description = Text.CleanOrNull(request.Description),
            Price = decimal.Round(request.Price, 2)
        };
        db.WorkItems.Add(work);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Заказ {OrderNumber}: добавлена работа {WorkName}, автор {Actor}", order.Number, name, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> RemoveWorkAsync(Guid id, Guid workId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден");
        }

        if (OrderStatusRules.IsClosed(order.Status))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderClosed, "Заказ закрыт, изменять состав нельзя");
        }

        var work = order.Works.FirstOrDefault(w => w.Id == workId);
        if (work is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Работа не найдена");
        }

        order.Works.Remove(work);
        db.WorkItems.Remove(work);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Заказ {OrderNumber}: удалена работа {WorkId}, автор {Actor}", order.Number, workId, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> AddPartAsync(Guid id, AddPartToOrderRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.ValidationFailed, "Количество должно быть больше нуля");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден");
        }

        if (OrderStatusRules.IsClosed(order.Status))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderClosed, "Заказ закрыт, изменять состав нельзя");
        }

        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == request.PartId, cancellationToken);
        if (part is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        if (part.Stock < request.Quantity)
        {
            logger.LogWarning("Заказ {OrderNumber}: запчасти {Article} не хватает, на складе {Stock}, нужно {Quantity}", order.Number, part.Article, part.Stock, request.Quantity);
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotEnoughStock, $"На складе только {part.Stock} шт.");
        }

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

        var saved = await TrySaveAsync(db, order.Number, cancellationToken);
        if (!saved)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, "Остаток запчасти изменился, повторите действие");
        }

        logger.LogInformation("Заказ {OrderNumber}: добавлена запчасть {Article} x {Quantity}, остаток {Stock}, автор {Actor}", order.Number, part.Article, request.Quantity, part.Stock, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
    }

    public async Task<OperationResult<ServiceOrderDetailsDto>> RemovePartAsync(Guid id, Guid orderPartId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var order = await LoadAsync(db, id, true, cancellationToken);
        if (order is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Заказ не найден");
        }

        if (OrderStatusRules.IsClosed(order.Status))
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.OrderClosed, "Заказ закрыт, изменять состав нельзя");
        }

        var line = order.Parts.FirstOrDefault(p => p.Id == orderPartId);
        if (line is null)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.NotFound, "Запчасть в заказе не найдена");
        }

        line.Part.Stock += line.Quantity;
        order.Parts.Remove(line);
        db.OrderParts.Remove(line);

        var saved = await TrySaveAsync(db, order.Number, cancellationToken);
        if (!saved)
        {
            return OperationResult<ServiceOrderDetailsDto>.Fail(ErrorCodes.Conflict, "Остаток запчасти изменился, повторите действие");
        }

        logger.LogInformation("Заказ {OrderNumber}: запчасть {Article} возвращена на склад, автор {Actor}", order.Number, line.Part.Article, session.CurrentUser?.Login);
        return OperationResult<ServiceOrderDetailsDto>.Ok(OrderMapper.ToDetails(order));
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

    private async Task<bool> TrySaveAsync(CarServiceDbContext db, int orderNumber, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            logger.LogWarning(exception, "Заказ {OrderNumber}: конфликт параллельного изменения", orderNumber);
            return false;
        }
    }
}
