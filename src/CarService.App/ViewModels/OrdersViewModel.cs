using System.Collections.ObjectModel;
using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.App.ViewModels.Dialogs;
using CarService.Contracts;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Vehicles;

namespace CarService.App.ViewModels;

public sealed record StatusFilter(string Label, OrderStatus? Status);

public sealed record StatusAction(OrderStatus Status, string Text, bool IsPrimary, bool IsDanger);

public sealed class OrdersViewModel : PageViewModel
{
    private readonly IServiceOrderService orders;
    private readonly ICustomerService customers;
    private readonly IVehicleService vehicles;
    private readonly IPartService parts;
    private readonly IDialogService dialogs;
    private StatusFilter selectedFilter;
    private string search = string.Empty;
    private ServiceOrderListItemDto? selected;
    private ServiceOrderDetailsDto? details;
    private int version;

    public OrdersViewModel(
        IServiceOrderService orders,
        ICustomerService customers,
        IVehicleService vehicles,
        IPartService parts,
        IDialogService dialogs)
    {
        this.orders = orders;
        this.customers = customers;
        this.vehicles = vehicles;
        this.parts = parts;
        this.dialogs = dialogs;

        Filters =
        [
            new StatusFilter("Все", null),
            new StatusFilter("Принят", OrderStatus.Created),
            new StatusFilter("В работе", OrderStatus.InProgress),
            new StatusFilter("Готов", OrderStatus.Completed),
            new StatusFilter("Выдан", OrderStatus.Issued),
            new StatusFilter("Отменён", OrderStatus.Cancelled)
        ];
        selectedFilter = Filters[0];

        NewOrderCommand = new AsyncRelayCommand(NewOrderAsync);
        ChangeStatusCommand = new AsyncRelayCommand(p => ChangeStatusAsync((OrderStatus)p!));
        AddWorkCommand = new AsyncRelayCommand(AddWorkAsync);
        AddPartCommand = new AsyncRelayCommand(AddPartAsync);
        RemoveWorkCommand = new AsyncRelayCommand(p => RemoveWorkAsync((WorkItemDto)p!));
        RemovePartCommand = new AsyncRelayCommand(p => RemovePartAsync((OrderPartDto)p!));
    }

    public override string Title => "Заказы";

    public IReadOnlyList<StatusFilter> Filters { get; }

    public ObservableCollection<ServiceOrderListItemDto> Items { get; } = [];

    public ObservableCollection<StatusAction> Actions { get; } = [];

    public ICommand NewOrderCommand { get; }
    public ICommand ChangeStatusCommand { get; }
    public ICommand AddWorkCommand { get; }
    public ICommand AddPartCommand { get; }
    public ICommand RemoveWorkCommand { get; }
    public ICommand RemovePartCommand { get; }

    public StatusFilter SelectedFilter
    {
        get => selectedFilter;
        set
        {
            if (SetProperty(ref selectedFilter, value))
            {
                _ = ReloadAsync();
            }
        }
    }

    public string Search
    {
        get => search;
        set
        {
            if (SetProperty(ref search, value))
            {
                _ = ReloadAsync();
            }
        }
    }

    public ServiceOrderListItemDto? Selected
    {
        get => selected;
        set
        {
            if (SetProperty(ref selected, value))
            {
                _ = LoadDetailsAsync(value?.Id);
            }
        }
    }

    public ServiceOrderDetailsDto? Details
    {
        get => details;
        private set
        {
            if (SetProperty(ref details, value))
            {
                Raise(nameof(HasDetails));
                Raise(nameof(IsEditable));
                Raise(nameof(NumberText));
                Raise(nameof(StatusValue));
                RebuildActions();
            }
        }
    }

    public bool HasDetails => details is not null;

    public bool IsEditable => details is not null && !OrderStatusRules.IsClosed(StatusValue);

    public string NumberText => details is null ? string.Empty : Formatting.Number(details.Number);

    public OrderStatus StatusValue => details is null ? OrderStatus.Created : Enum.Parse<OrderStatus>(details.Order.Status);

    public override Task LoadAsync() => ReloadAsync();

    private Task ReloadAsync() => RunAsync(async () =>
    {
        var current = ++version;
        IsLoading = true;
        try
        {
            var list = await orders.ListAsync(new OrderFilter(SelectedFilter.Status, Search), Token);
            if (current != version)
            {
                return;
            }

            var keep = Selected?.Id;
            Items.Clear();
            foreach (var item in list)
            {
                Items.Add(item);
            }

            var restored = list.FirstOrDefault(i => i.Id == keep) ?? (list.Count > 0 ? list[0] : null);
            if (!Equals(restored, selected))
            {
                selected = restored;
                Raise(nameof(Selected));
            }

            await LoadDetailsCoreAsync(restored?.Id);
        }
        finally
        {
            IsLoading = false;
        }
    });

    private Task LoadDetailsAsync(Guid? id) => RunAsync(() => LoadDetailsCoreAsync(id));

    private async Task LoadDetailsCoreAsync(Guid? id)
    {
        if (id is null)
        {
            Details = null;
            return;
        }

        var result = await orders.GetAsync(id.Value, Token);
        Details = result.IsSuccess ? result.Value : null;
    }

    private void RebuildActions()
    {
        Actions.Clear();
        if (details is null)
        {
            return;
        }

        foreach (var next in OrderStatusRules.NextStatuses(StatusValue))
        {
            Actions.Add(new StatusAction(next, Formatting.StatusAction(next), next != OrderStatus.Cancelled, next == OrderStatus.Cancelled));
        }
    }

    private Task NewOrderAsync() => RunAsync(async () =>
    {
        var list = await customers.ListAsync(null, Token);
        var dialog = new OrderCreateDialogViewModel(orders, vehicles, list);
        if (dialogs.Show(dialog))
        {
            await ReloadAsync();
            var created = Items.FirstOrDefault(i => i.Id == dialog.CreatedOrderId);
            if (created is not null)
            {
                Selected = created;
            }
        }
    });

    private Task ChangeStatusAsync(OrderStatus status) => RunAsync(async () =>
    {
        if (details is null)
        {
            return;
        }

        if (status == OrderStatus.Cancelled)
        {
            var confirm = new ConfirmDialogViewModel("Отмена заказа", "Заказ будет отменён, зарезервированные запчасти вернутся на склад.", "Отменить заказ", true);
            if (!dialogs.Show(confirm))
            {
                return;
            }
        }

        var result = await orders.ChangeStatusAsync(details.Order.Id, new ChangeOrderStatusRequest(status.ToString()), Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await ReloadAsync();
    });

    private Task AddWorkAsync() => RunAsync(async () =>
    {
        if (details is not null && dialogs.Show(new WorkDialogViewModel(orders, details.Order.Id)))
        {
            await ReloadAsync();
        }
    });

    private Task AddPartAsync() => RunAsync(async () =>
    {
        if (details is null)
        {
            return;
        }

        var catalog = await parts.ListAsync(null, false, Token);
        if (dialogs.Show(new OrderPartDialogViewModel(orders, details.Order.Id, catalog.Where(p => p.Stock > 0).ToList())))
        {
            await ReloadAsync();
        }
    });

    private Task RemoveWorkAsync(WorkItemDto work) => RunAsync(async () =>
    {
        if (details is null)
        {
            return;
        }

        var result = await orders.RemoveWorkAsync(details.Order.Id, work.Id, Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await ReloadAsync();
    });

    private Task RemovePartAsync(OrderPartDto line) => RunAsync(async () =>
    {
        if (details is null)
        {
            return;
        }

        var result = await orders.RemovePartAsync(details.Order.Id, line.Id, Token);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        await ReloadAsync();
    });
}
