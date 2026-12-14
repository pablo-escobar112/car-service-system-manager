using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using CarService.App.Infrastructure;
using CarService.App.ViewModels;
using CarService.App.Views;
using CarService.Data;
using CarService.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace CarService.App;

public partial class App : Application
{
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

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables("CARSERVICE_")
            .Build();

        var settings = configuration.GetSection("Database").Get<DatabaseSettings>() ?? new DatabaseSettings();

        var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CarService", "logs", "carservice-.log");
        var serilog = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddSerilog(serilog, dispose: true));
        services.AddCarServiceData(settings);
        services.AddCarServiceModules();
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
            await provider.GetRequiredService<DatabaseInitializer>().InitializeAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Не удалось подготовить базу данных");
            MessageBox.Show("Не удалось подключиться к базе данных. Проверьте, что сервер PostgreSQL запущен и параметры подключения в appsettings.json указаны верно. Подробности записаны в журнал.", "Автосервис", MessageBoxButton.OK, MessageBoxImage.Error);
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
