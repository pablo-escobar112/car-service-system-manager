using System.Windows.Input;
using CarService.App.Infrastructure;
using CarService.Contracts;
using CarService.Modules.Auth;
using Microsoft.Extensions.Logging;

namespace CarService.App.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly IAuthService auth;
    private string login = string.Empty;
    private string fullName = string.Empty;
    private string? errorMessage;
    private bool isFirstRun;
    private bool isChecking = true;

    public LoginViewModel(IAuthService auth)
    {
        this.auth = auth;
        SubmitCommand = new AsyncRelayCommand(SubmitAsync, () => !isChecking);
    }

    public event Action? SignedIn;

    public ICommand SubmitCommand { get; }

    public string Password { get; set; } = string.Empty;

    public string Login
    {
        get => login;
        set => SetProperty(ref login, value);
    }

    public string FullName
    {
        get => fullName;
        set => SetProperty(ref fullName, value);
    }

    public string? ErrorMessage
    {
        get => errorMessage;
        private set
        {
            if (SetProperty(ref errorMessage, value))
            {
                Raise(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(errorMessage);

    public bool IsFirstRun
    {
        get => isFirstRun;
        private set
        {
            if (SetProperty(ref isFirstRun, value))
            {
                Raise(nameof(Heading));
                Raise(nameof(Hint));
                Raise(nameof(SubmitText));
            }
        }
    }

    public string Heading => IsFirstRun ? "Первый запуск" : "Вход";

    public string Hint => IsFirstRun
        ? "Создайте учётную запись администратора, с неё начнётся работа"
        : "Введите логин и пароль сотрудника";

    public string SubmitText => IsFirstRun ? "Создать и войти" : "Войти";

    public async Task InitializeAsync()
    {
        try
        {
            IsFirstRun = !await auth.HasUsersAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            Log?.LogError(exception, "Не удалось проверить список пользователей");
            ErrorMessage = "Нет подключения к базе данных. Проверьте настройки и пароль в переменной CARSERVICE_DB_PASSWORD.";
        }
        finally
        {
            isChecking = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private async Task SubmitAsync()
    {
        ErrorMessage = null;
        try
        {
            var result = IsFirstRun
                ? await auth.RegisterFirstAdministratorAsync(new CreateUserRequest(Login, FullName, Password, UserRole.Administrator), CancellationToken.None)
                : await auth.LoginAsync(new LoginRequest(Login, Password), CancellationToken.None);

            if (result.IsSuccess)
            {
                SignedIn?.Invoke();
            }
            else
            {
                ErrorMessage = result.Error!.Message;
            }
        }
        catch (Exception exception)
        {
            Log?.LogError(exception, "Ошибка при входе");
            ErrorMessage = "Нет подключения к базе данных";
        }
    }
}
