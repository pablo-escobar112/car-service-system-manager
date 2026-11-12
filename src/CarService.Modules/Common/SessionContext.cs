using CarService.Contracts;

namespace CarService.Modules.Common;

public interface ISessionContext
{
    UserDto? CurrentUser { get; }
    bool IsAdministrator { get; }
    void SignIn(UserDto user);
    void SignOut();
}

public sealed class SessionContext : ISessionContext
{
    public UserDto? CurrentUser { get; private set; }

    public bool IsAdministrator => CurrentUser?.Role == UserRole.Administrator;

    public void SignIn(UserDto user) => CurrentUser = user;

    public void SignOut() => CurrentUser = null;
}
