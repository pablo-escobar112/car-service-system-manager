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
    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class PartService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<PartService> logger) : IPartService
{
    public async Task<IReadOnlyList<PartDto>> ListAsync(string? search, bool onlyLowStock, CancellationToken cancellationToken)
    {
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
        var validation = Validate(request);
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
            Price = decimal.Round(request.Price, 2),
            Stock = request.Stock,
            MinStock = request.MinStock
        };
        db.Parts.Add(part);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Запчасть {Article} добавлена, остаток {Stock}, автор {Actor}", article, part.Stock, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult<PartDto>> UpdateAsync(Guid id, SavePartRequest request, CancellationToken cancellationToken)
    {
        var validation = Validate(request);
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

        part.Article = article;
        part.Name = Text.Clean(request.Name);
        part.Price = decimal.Round(request.Price, 2);
        part.Stock = request.Stock;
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

        logger.LogInformation("Запчасть {PartId} изменена, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult<PartDto>.Ok(ToDto(part));
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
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
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Запчасть {PartId} удалена, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }

    private static string? Validate(SavePartRequest request)
    {
        if (Text.Clean(request.Article).Length == 0)
        {
            return "Укажите артикул";
        }

        if (Text.Clean(request.Name).Length == 0)
        {
            return "Укажите название запчасти";
        }

        if (request.Price < 0)
        {
            return "Цена не может быть отрицательной";
        }

        if (request.Stock < 0 || request.MinStock < 0)
        {
            return "Остаток не может быть отрицательным";
        }

        return null;
    }

    private static PartDto ToDto(Part part) =>
        new(part.Id, part.Article, part.Name, part.Price, part.Stock, part.MinStock);
}
