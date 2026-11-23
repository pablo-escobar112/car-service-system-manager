using System.Collections.ObjectModel;
using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.App.ViewModels.Dialogs;
using CarService.Contracts;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Vehicles;

namespace CarService.App.ViewModels;

public sealed class VehiclesViewModel : PageViewModel
{
    private readonly IVehicleService service;
    private readonly ICustomerService customers;
    private readonly ISessionContext session;
    private readonly IDialogService dialogs;
    private string search = string.Empty;
    private VehicleListItemDto? selected;
    private int version;

    public VehiclesViewModel(IVehicleService service, ICustomerService customers, ISessionContext session, IDialogService dialogs)
    {
        this.service = service;
        this.customers = customers;
        this.session = session;
        this.dialogs = dialogs;
        AddCommand = new AsyncRelayCommand(AddAsync);
        EditCommand = new AsyncRelayCommand(EditAsync, () => selected is not null);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => selected is not null && IsAdministrator);
    }

    public override string Title => "Автомобили";

    public ObservableCollection<VehicleListItemDto> Items { get; } = [];

    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }

    public bool IsAdministrator => session.IsAdministrator;

    public string Search
    {
        get => search;
        set
        {
            if (SetProperty(ref search, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public VehicleListItemDto? Selected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var current = ++version;
        IsLoading = true;
        try
        {
            var list = await service.ListAsync(null, Search, Token);
            if (current != version)
            {
                return;
            }

            Items.Clear();
            foreach (var item in list)
            {
                Items.Add(item);
            }
        }
        finally
        {
            IsLoading = false;
        }
    });

    private Task AddAsync() => RunAsync(async () =>
    {
        var owners = await customers.ListAsync(null, Token);
        if (dialogs.Show(new VehicleDialogViewModel(service, owners)))
        {
            await LoadAsync();
        }
    });

    private Task EditAsync() => RunAsync(async () =>
    {
        if (selected is null)
        {
            return;
        }

        var owners = await customers.ListAsync(null, Token);
        if (dialogs.Show(new VehicleDialogViewModel(service, owners, selected)))
        {
            await LoadAsync();
        }
    });

    private Task DeleteAsync() => RunAsync(async () =>
    {
        if (selected is null)
        {
            return;
        }

        var confirm = new ConfirmDialogViewModel("Удаление автомобиля", $"Удалить автомобиль {selected.Make} {selected.Model} ({selected.RegistrationNumber})?", "Удалить", true);
        if (!dialogs.Show(confirm))
        {
            return;
        }

        var result = await service.DeleteAsync(selected.Id, Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await LoadAsync();
    });
}
