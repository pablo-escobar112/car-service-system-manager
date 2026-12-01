using System.Net.Mail;
using CarService.Contracts;
using CarService.Data;
using CarService.Data.Entities;
using CarService.Modules.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CarService.Modules.Customers;

public interface ICustomerService
{
    Task<IReadOnlyList<CustomerListItemDto>> ListAsync(string? search, CancellationToken cancellationToken);
    Task<OperationResult<CustomerDto>> CreateAsync(SaveCustomerRequest request, CancellationToken cancellationToken);
    Task<OperationResult<CustomerDto>> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken cancellationToken);
    Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class CustomerService(
    IDbContextFactory<CarServiceDbContext> factory,
    ISessionContext session,
    ILogger<CustomerService> logger) : ICustomerService
{
    public async Task<IReadOnlyList<CustomerListItemDto>> ListAsync(string? search, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Customers.AsNoTracking();

        var term = Text.Clean(search).ToLowerInvariant();
        if (term.Length > 0)
        {
            query = query.Where(c => c.FullName.ToLower().Contains(term) || c.Phone.Contains(term));
        }

        return await query
            .OrderBy(c => c.FullName)
            .Select(c => new CustomerListItemDto(c.Id, c.FullName, c.Phone, c.Email, c.Vehicles.Count, c.Orders.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<OperationResult<CustomerDto>> CreateAsync(SaveCustomerRequest request, CancellationToken cancellationToken)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            return OperationResult<CustomerDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            FullName = Text.Clean(request.FullName),
            Phone = Text.Clean(request.Phone),
            Email = Text.CleanOrNull(request.Email)
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Клиент {CustomerId} создан, автор {Actor}", customer.Id, session.CurrentUser?.Login);
        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult<CustomerDto>> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken cancellationToken)
    {
        var validation = Validate(request);
        if (validation is not null)
        {
            return OperationResult<CustomerDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (customer is null)
        {
            return OperationResult<CustomerDto>.Fail(ErrorCodes.NotFound, "Клиент не найден");
        }

        customer.FullName = Text.Clean(request.FullName);
        customer.Phone = Text.Clean(request.Phone);
        customer.Email = Text.CleanOrNull(request.Email);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Клиент {CustomerId} изменён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.IsAdministrator)
        {
            return OperationResult.Fail(ErrorCodes.Forbidden, "Удалять клиентов может только администратор");
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (customer is null)
        {
            return OperationResult.Fail(ErrorCodes.NotFound, "Клиент не найден");
        }

        var hasDependencies = await db.Vehicles.AnyAsync(v => v.CustomerId == id, cancellationToken)
            || await db.Orders.AnyAsync(o => o.CustomerId == id, cancellationToken);
        if (hasDependencies)
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "У клиента есть автомобили или заказы, удаление невозможно");
        }

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Клиент {CustomerId} удалён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }

    private static string? Validate(SaveCustomerRequest request)
    {
        if (Text.Clean(request.FullName).Length < 3)
        {
            return "Укажите ФИО клиента";
        }

        var digits = Text.Clean(request.Phone).Count(char.IsDigit);
        if (digits < 10 || digits > 15)
        {
            return "Телефон: от 10 до 15 цифр";
        }

        var email = Text.CleanOrNull(request.Email);
        if (email is not null && !MailAddress.TryCreate(email, out _))
        {
            return "Некорректный адрес электронной почты";
        }

        return null;
    }

    private static CustomerDto ToDto(Customer customer) =>
        new(customer.Id, customer.FullName, customer.Phone, customer.Email);
}
