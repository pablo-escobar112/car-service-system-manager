using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Parts;

public interface IPartService
{
    Task<IReadOnlyList<PartDto>> ListAsync(string? search, bool onlyLowStock, CancellationToken cancellationToken);
    Task<OperationResult<PartDto>> CreateAsync(SavePartRequest request, CancellationToken cancellationToken);
    Task<OperationResult<PartDto>> UpdateAsync(Guid id, SavePartRequest request, CancellationToken cancellationToken);
    Task<OperationResult<PartDto>> ReceiveAsync(Guid id, StockReceiptRequest request, CancellationToken cancellationToken);
    Task<OperationResult<PartDto>> AdjustStockAsync(Guid id, StockAdjustmentRequest request, CancellationToken cancellationToken);
    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Складской модуль: редактирование характеристик (артикул, название, цена, минимальный остаток) не трогает остаток,
/// остаток меняют только поступление, корректировка и списание/возврат при работе с заказом.
/// </summary>
public sealed class PartService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<PartService> logger) : IPartService
{
    private const int MaxStock = 1_000_000;
    private const string LockPartSql = """SELECT "Id" FROM parts WHERE "Id" = {0} FOR UPDATE""";

    public async Task<IReadOnlyList<PartDto>> ListAsync(string? search, bool onlyLowStock, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return [];
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Parts.AsNoTracking();

        var term = Text.Clean(search).ToLowerInvariant();
        if (term.Length > 0)
        {
            query = query.Where(p => p.Name.ToLower().Contains(term) || p.Article.ToLower().Contains(term));
        }

        if (onlyLowStock)
        {
            query = query.Where(p => p.Stock <= p.MinStock);
        }

        return await query
            .OrderBy(p => p.Name)
            .Select(p => new PartDto(p.Id, p.Article, p.Name, p.Price, p.Stock, p.MinStock))
            .ToListAsync(cancellationToken);
    }

    public async Task<OperationResult<PartDto>> CreateAsync(SavePartRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<PartDto>();
        }

        var validation = Validate(request, checkStock: true);
        if (validation is not null)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        var article = Text.Clean(request.Article).ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.Parts.AnyAsync(p => p.Article == article, cancellationToken))
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, "Запчасть с таким артикулом уже есть");
        }

        var part = new Part
        {
            Id = Guid.NewGuid(),
            Article = article,
            Name = Text.Clean(request.Name),
            Price = Text.RoundMoney(request.Price),
            Stock = request.Stock,
            MinStock = request.MinStock
        };
        db.Parts.Add(part);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbErrors.IsUniqueViolation(exception))
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, "Запчасть с таким артикулом уже есть");
        }

        logger.LogInformation("Запчасть {Article} добавлена, начальный остаток {Stock}, автор {Actor}", article, part.Stock, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult<PartDto>> UpdateAsync(Guid id, SavePartRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<PartDto>();
        }

        var validation = Validate(request, checkStock: false);
        if (validation is not null)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        var article = Text.Clean(request.Article).ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (part is null)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        if (await db.Parts.AnyAsync(p => p.Article == article && p.Id != id, cancellationToken))
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, "Запчасть с таким артикулом уже есть");
        }

        // Остаток при редактировании карточки не изменяется: request.Stock игнорируется.
        part.Article = article;
        part.Name = Text.Clean(request.Name);
        part.Price = Text.RoundMoney(request.Price);
        part.MinStock = request.MinStock;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning("Запчасть {PartId} изменена другим пользователем", id);
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, "Запись изменена другим пользователем, обновите список");
        }
        catch (DbUpdateException exception) when (DbErrors.IsUniqueViolation(exception))
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, "Запчасть с таким артикулом уже есть");
        }

        logger.LogInformation("Запчасть {PartId} изменена, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult<PartDto>> ReceiveAsync(Guid id, StockReceiptRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<PartDto>();
        }

        if (request.Quantity <= 0 || request.Quantity > MaxStock)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.ValidationFailed, $"Количество поступления: от 1 до {MaxStock}");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(LockPartSql, new object[] { id }, cancellationToken);
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (part is null)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        if ((long)part.Stock + request.Quantity > MaxStock)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.ValidationFailed, $"Остаток не может превышать {MaxStock}");
        }

        part.Stock += request.Quantity;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Запчасть {Article}: поступление {Quantity}, остаток {Stock}, автор {Actor}", part.Article, request.Quantity, part.Stock, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult<PartDto>> AdjustStockAsync(Guid id, StockAdjustmentRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<PartDto>();
        }

        if (request.NewStock < 0 || request.NewStock > MaxStock)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.ValidationFailed, $"Остаток: от 0 до {MaxStock}");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(LockPartSql, new object[] { id }, cancellationToken);
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (part is null)
        {
            return OperationResult<PartDto>.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        if (part.Stock != request.ExpectedStock)
        {
            logger.LogWarning("Запчасть {Article}: корректировка отклонена, ожидался остаток {Expected}, сейчас {Actual}", part.Article, request.ExpectedStock, part.Stock);
            return OperationResult<PartDto>.Fail(ErrorCodes.Conflict, $"Остаток уже изменился (сейчас {part.Stock} шт.), обновите список");
        }

        var previous = part.Stock;
        part.Stock = request.NewStock;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Запчасть {Article}: корректировка остатка {Previous} -> {Stock}, автор {Actor}", part.Article, previous, part.Stock, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn();
        }

        if (!session.IsAdministrator)
        {
            return OperationResult.Fail(ErrorCodes.Forbidden, "Удалять запчасти может только администратор");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var part = await db.Parts.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (part is null)
        {
            return OperationResult.Fail(ErrorCodes.NotFound, "Запчасть не найдена");
        }

        if (await db.OrderParts.AnyAsync(op => op.PartId == id, cancellationToken))
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "Запчасть использована в заказах, удаление невозможно");
        }

        db.Parts.Remove(part);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbErrors.IsForeignKeyViolation(exception))
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "Запчасть использована в заказах, удаление невозможно");
        }

        logger.LogInformation("Запчасть {PartId} удалена, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }

    private static string? Validate(SavePartRequest request, bool checkStock)
    {
        var article = Text.Clean(request.Article);
        if (article.Length == 0 || article.Length > 32)
        {
            return "Артикул: от 1 до 32 символов";
        }

        var name = Text.Clean(request.Name);
        if (name.Length == 0 || name.Length > 128)
        {
            return "Название запчасти: от 1 до 128 символов";
        }

        if (request.Price < 0 || request.Price > Text.MaxMoney)
        {
            return "Цена: от 0 до 1 000 000";
        }

        if (request.MinStock < 0 || request.MinStock > MaxStock)
        {
            return $"Минимальный остаток: от 0 до {MaxStock}";
        }

        if (checkStock && (request.Stock < 0 || request.Stock > MaxStock))
        {
            return $"Остаток: от 0 до {MaxStock}";
        }

        return null;
    }

    private static PartDto ToDto(Part part) =>
        new(part.Id, part.Article, part.Name, part.Price, part.Stock, part.MinStock);
}
