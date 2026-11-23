using CarService.Contracts;
using CarService.Modules.Vehicles;

namespace CarService.App.ViewModels.Dialogs;

public sealed class VehicleDialogViewModel : DialogViewModel
{
    private readonly IVehicleService service;
    private readonly VehicleListItemDto? existing;
    private CustomerListItemDto? customer;
    private string make;
    private string model;
    private string plate;
    private string year;

    public VehicleDialogViewModel(
        IVehicleService service,
        IReadOnlyList<CustomerListItemDto> customers,
        VehicleListItemDto? existing = null,
        Guid? customerId = null)
    {
        this.service = service;
        this.existing = existing;
        Customers = customers;
        make = existing?.Make ?? string.Empty;
        model = existing?.Model ?? string.Empty;
        plate = existing?.RegistrationNumber ?? string.Empty;
        year = existing?.Year?.ToString() ?? string.Empty;
        var ownerId = existing?.CustomerId ?? customerId;
        customer = customers.FirstOrDefault(c => c.Id == ownerId);
    }

    public override string Title => existing is null ? "Новый автомобиль" : "Карточка автомобиля";

    public IReadOnlyList<CustomerListItemDto> Customers { get; }

    public CustomerListItemDto? Customer
    {
        get => customer;
        set => SetProperty(ref customer, value);
    }

    public string Make
    {
        get => make;
        set => SetProperty(ref make, value);
    }

    public string Model
    {
        get => model;
        set => SetProperty(ref model, value);
    }

    public string Plate
    {
        get => plate;
        set => SetProperty(ref plate, value);
    }

    public string Year
    {
        get => year;
        set => SetProperty(ref year, value);
    }

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        if (Customer is null)
        {
            return "Выберите владельца";
        }

        int? parsedYear = null;
        if (!string.IsNullOrWhiteSpace(Year))
        {
            if (!TryParseInt(Year, out var value))
            {
                return "Год выпуска должен быть числом";
            }

            parsedYear = value;
        }

        var request = new SaveVehicleRequest(Customer.Id, Make, Model, Plate, parsedYear);
        var result = existing is null
            ? await service.CreateAsync(request, cancellationToken)
            : await service.UpdateAsync(existing.Id, request, cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
