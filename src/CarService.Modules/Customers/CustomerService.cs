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
        if (!session.IsSignedIn())
        {
            return Array.Empty<CustomerListItemDto>();
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Customers.AsNoTracking();

        var term = Text.Clean(search).ToLowerInvariant();
        var digits = Text.Digits(search);
        if (term.Length > 0)
        {
            query = digits.Length > 0
                ? query.Where(c => c.FullName.ToLower().Contains(term) || c.Phone.Contains(digits))
                : query.Where(c => c.FullName.ToLower().Contains(term));
        }

        return await query
            .OrderBy(c => c.FullName)
            .Select(c => new CustomerListItemDto(c.Id, c.FullName, c.Phone, c.Email, c.Vehicles.Count, c.Orders.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<OperationResult<CustomerDto>> CreateAsync(SaveCustomerRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<CustomerDto>();
        }

        var validation = Validate(request, out var name, out var phone, out var email);
        if (validation is not null)
        {
            return OperationResult<CustomerDto>.Fail(ErrorCodes.ValidationFailed, validation);
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var customer = new Customer
        {
            Id = Guid.NewGuid(),
            FullName = name,
            Phone = phone,
            Email = email
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Клиент {CustomerId} создан, автор {Actor}", customer.Id, session.CurrentUser?.Login);
        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult<CustomerDto>> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn<CustomerDto>();
        }

        var validation = Validate(request, out var name, out var phone, out var email);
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

        customer.FullName = name;
        customer.Phone = phone;
        customer.Email = email;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Клиент {CustomerId} изменён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.IsSignedIn())
        {
            return Access.NotSignedIn();
        }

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
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsForeignKeyViolation(ex))
        {
            return OperationResult.Fail(ErrorCodes.HasDependencies, "У клиента появились связанные записи, удаление невозможно");
        }

        logger.LogInformation("Клиент {CustomerId} удалён, автор {Actor}", id, session.CurrentUser?.Login);
        return OperationResult.Ok();
    }

    private static string? Validate(SaveCustomerRequest request, out string name, out string phone, out string? email)
    {
        name = Text.Clean(request.FullName);
        phone = string.Empty;
        email = Text.CleanOrNull(request.Email);

        if (!Text.IsValidPersonName(name))
        {
            return "ФИО: от 3 до 128 символов, только буквы, пробелы, дефис и точка";
        }

        var normalizedPhone = Text.NormalizePhone(request.Phone);
        if (normalizedPhone is null)
        {
            return "Телефон: от 10 до 15 цифр, допустимы пробелы, дефис, скобки и плюс в начале";
        }

        phone = normalizedPhone;

        if (email is not null && (email.Length > 128 || !MailAddress.TryCreate(email, out _)))
        {
            return "Некорректный адрес электронной почты";
        }

        return null;
    }

    private static CustomerDto ToDto(Customer customer) =>
        new(customer.Id, customer.FullName, customer.Phone, customer.Email);
}
