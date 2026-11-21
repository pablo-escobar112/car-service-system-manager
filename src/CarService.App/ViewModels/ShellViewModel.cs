using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.Contracts;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using Microsoft.Extensions.DependencyInjection;

namespace CarService.App.ViewModels;

public sealed record NavigationItem(string Title, string IconKey, Type PageType, bool AdministratorOnly);

public sealed class ShellViewModel : ViewModelBase
{
    private readonly IServiceProvider provider;
    private readonly IAuthService auth;
    private NavigationItem? current;
    private PageViewModel? page;

    public ShellViewModel(IServiceProvider provider, ISessionContext session, IAuthService auth)
    {
        this.provider = provider;
        this.auth = auth;
        User = session.CurrentUser!;

        var all = new List<NavigationItem>
        {
            new("Обзор", "IconLayoutDashboard", typeof(DashboardViewModel), false),
            new("Заказы", "IconClipboardList", typeof(OrdersViewModel), false),
            new("Клиенты", "IconUsers", typeof(CustomersViewModel), false),
            new("Автомобили", "IconCar", typeof(VehiclesViewModel), false),
            new("Запчасти", "IconPackage", typeof(PartsViewModel), false),
            new("Сотрудники", "IconUserCog", typeof(UsersViewModel), true)
        };
        Items = all.Where(i => !i.AdministratorOnly || session.IsAdministrator).ToList();

        LogoutCommand = new RelayCommand(Logout);
        _ = NavigateAsync(Items[0]);
    }

    public event Action? LoggedOut;

    public UserDto User { get; }

    public IReadOnlyList<NavigationItem> Items { get; }

    public ICommand LogoutCommand { get; }

    public string RoleText => Formatting.Role(User.Role);

    public NavigationItem? Current
    {
        get => current;
        set
        {
            if (value is not null && value != current)
            {
                _ = NavigateAsync(value);
            }
        }
    }

    public PageViewModel? Page
    {
        get => page;
        private set => SetProperty(ref page, value);
    }

    private async Task NavigateAsync(NavigationItem item)
    {
        if (current == item)
        {
            return;
        }

        var previous = page;
        current = item;
        Raise(nameof(Current));
        var next = (PageViewModel)provider.GetRequiredService(item.PageType);
        Page = next;
        previous?.Dispose();
        await next.LoadAsync();
    }

    private void Logout()
    {
        page?.Dispose();
        auth.Logout();
        LoggedOut?.Invoke();
    }
}
