using CarService.Contracts;
using CarService.Modules.Users;

namespace CarService.App.ViewModels.Dialogs;

public sealed class UserDialogViewModel(IUserService service) : DialogViewModel
{
    private string login = string.Empty;
    private string fullName = string.Empty;
    private UserRole role = UserRole.Manager;

    public override string Title => "Новый сотрудник";

    public override string SubmitText => "Создать";

    public IReadOnlyList<UserRole> Roles { get; } = [UserRole.Manager, UserRole.Administrator];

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

    public UserRole Role
    {
        get => role;
        set => SetProperty(ref role, value);
    }

    public string Password { get; set; } = string.Empty;

    protected override async Task<string?> SubmitAsync(CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(new CreateUserRequest(Login, FullName, Password, Role), cancellationToken);
        return result.IsSuccess ? null : result.Error!.Message;
    }
}
