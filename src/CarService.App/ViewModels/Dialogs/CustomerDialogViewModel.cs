using CarService.Contracts;
using CarService.Modules.Customers;

namespace CarService.App.ViewModels.Dialogs;

public sealed class CustomerDialogViewModel(ICustomerService service, CustomerListItemDto? existing = null) : DialogViewModel
{
    private string fullName = existing?.FullName ?? string.Empty;
    private string phone = existing?.Phone ?? string.Empty;
    private string email = existing?.Email ?? string.Empty;

    public override string Title => existing is null ? "Новый клиент" : "Карточка клиента";

    public string FullName
    {
        get => fullName;
        set => SetProperty(ref fullName, value);
    }

    public string Phone
    {
        get => phone;
        set => SetProperty(ref phone, value);
    }

    public string Email
    {
        get => email;
        set => SetProperty(ref email, value);
    }

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        var request = new SaveCustomerRequest(FullName, Phone, Email);
        var result = existing is null
            ? await service.CreateAsync(request, cancellationToken)
            : await service.UpdateAsync(existing.Id, request, cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
