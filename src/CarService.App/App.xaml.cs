using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using CarService.App.Infrastructure;
using CarService.App.Infrastructure.Server;
using CarService.App.ViewModels;
using CarService.App.Views;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace CarService.App;

public partial class App : Application
{
    public const string DefaultServerUrl = "http://localhost:5080";
    private ServiceProvider? provider;
    private ILogger<App>? logger;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var culture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")));

        // Адрес сервера: appsettings.json (Server:Url) или переменная CARSERVICE_Server__Url. Параметров PostgreSQL у клиента нет.
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables("CARSERVICE_")
            .Build();
        var serverUrl = configuration["Server:Url"];
        if (string.IsNullOrWhiteSpace(serverUrl))
            serverUrl = DefaultServerUrl;

        var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CarService", "logs", "carservice-.log");
        var serilog = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddSerilog(serilog, dispose: true));
        // Все операции выполняет сервер: интерфейсы модулей реализованы вызовами HTTP API.
        services.AddSingleton(new ServerClient(serverUrl));
        services.AddSingleton<ISessionContext, SessionContext>();
        services.AddSingleton<IAuthService, RemoteAuthService>();
        services.AddSingleton<IUserService, RemoteUserService>();
        services.AddSingleton<ICustomerService, RemoteCustomerService>();
        services.AddSingleton<IVehicleService, RemoteVehicleService>();
        services.AddSingleton<IPartService, RemotePartService>();
        services.AddSingleton<IServiceOrderService, RemoteServiceOrderService>();
        services.AddSingleton<IDashboardService, RemoteDashboardService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<ShellViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<OrdersViewModel>();
        services.AddTransient<CustomersViewModel>();
        services.AddTransient<VehiclesViewModel>();
        services.AddTransient<PartsViewModel>();
        services.AddTransient<UsersViewModel>();
        provider = services.BuildServiceProvider();

        logger = provider.GetRequiredService<ILogger<App>>();
        ViewModelBase.Log = logger;
        DispatcherUnhandledException += (_, args) =>
        {
            logger.LogError(args.Exception, "Необработанное исключение");
            MessageBox.Show("Произошла непредвиденная ошибка. Подробности записаны в журнал.", "Автосервис", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            // Проверка связи с сервером; базу данных сервер создаёт сам.
            await provider.GetRequiredService<IAuthService>().HasUsersAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Сервер недоступен: {Url}", serverUrl);
            MessageBox.Show($"Не удалось подключиться к серверу автосервиса ({serverUrl}). Проверьте, что сервер запущен (docker compose up -d) и адрес Server:Url в appsettings.json указан верно. Подробности записаны в журнал.", "Автосервис", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ShowLogin();
    }

    private void ShowLogin()
    {
        var viewModel = provider!.GetRequiredService<LoginViewModel>();
        var window = new LoginWindow(viewModel);
        viewModel.SignedIn += () =>
        {
            ShowMain();
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            if (MainWindow is not { IsVisible: true })
            {
                Shutdown();
            }
        };
        MainWindow = window;
        window.Show();
        _ = viewModel.InitializeAsync();
    }

    private void ShowMain()
    {
        var shell = provider!.GetRequiredService<ShellViewModel>();
        var window = new MainWindow(shell);
        shell.LoggedOut += () =>
        {
            window.Closed -= OnMainClosed;
            window.Close();
            ShowLogin();
        };
        window.Closed += OnMainClosed;
        MainWindow = window;
        window.Show();
    }

    private void OnMainClosed(object? sender, EventArgs e) => Shutdown();

    protected override void OnExit(ExitEventArgs e)
    {
        provider?.Dispose();
        base.OnExit(e);
    }
}
