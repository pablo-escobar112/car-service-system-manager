using CarService.App.Infrastructure;
using Microsoft.Extensions.Logging;
using CarService.Contracts;
using CarService.Modules.Orders;
using CarService.Modules.Vehicles;

namespace CarService.App.ViewModels.Dialogs;

public sealed class OrderCreateDialogViewModel : DialogViewModel
{
    private readonly IServiceOrderService orders;
    private readonly IVehicleService vehicleService;
    private CustomerListItemDto? customer;
    private VehicleListItemDto? vehicle;
    private IReadOnlyList<VehicleListItemDto> vehicles = [];
    private string problem = string.Empty;

    public OrderCreateDialogViewModel(
        IServiceOrderService orders,
        IVehicleService vehicleService,
        IReadOnlyList<CustomerListItemDto> customers)
    {
        this.orders = orders;
        this.vehicleService = vehicleService;
        Customers = customers;
    }

    public override string Title => "Новый заказ";

    public override string SubmitText => "Создать заказ";

    public Guid? CreatedOrderId { get; private set; }

    public IReadOnlyList<CustomerListItemDto> Customers { get; }

    public IReadOnlyList<VehicleListItemDto> Vehicles
    {
        get => vehicles;
        private set => SetProperty(ref vehicles, value);
    }

    public CustomerListItemDto? Customer
    {
        get => customer;
        set
        {
            if (SetProperty(ref customer, value))
            {
                Vehicle = null;
                _ = LoadVehiclesAsync(value?.Id);
            }
        }
    }

    public VehicleListItemDto? Vehicle
    {
        get => vehicle;
        set => SetProperty(ref vehicle, value);
    }

    public string Problem
    {
        get => problem;
        set => SetProperty(ref problem, value);
    }

    private async Task LoadVehiclesAsync(Guid? customerId)
    {
        if (customerId is null)
        {
            Vehicles = [];
            return;
        }

        try
        {
            var list = await vehicleService.ListAsync(customerId, null, CancellationToken.None);
            if (Customer?.Id == customerId)
            {
                Vehicles = list;
                Vehicle = list.Count == 1 ? list[0] : null;
            }
        }
        catch (Exception exception)
        {
            ViewModelBase.Log?.LogError(exception, "Не удалось загрузить автомобили клиента {CustomerId}", customerId);
            ErrorMessage = "Не удалось загрузить автомобили клиента";
        }
    }

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        if (Customer is null)
        {
            return "Выберите клиента";
        }

        if (Vehicle is null)
        {
            return "Выберите автомобиль клиента";
        }

        var request = new CreateServiceOrderRequest(Customer.Id, Vehicle.Id, Problem, DateOnly.FromDateTime(DateTime.Today));
        var result = await orders.CreateAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            return result.Error!.Message;
        }

        CreatedOrderId = result.Value!.Order.Id;
        return null;
    }
}
