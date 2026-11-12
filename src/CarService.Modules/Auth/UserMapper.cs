using CarService.Contracts;
using CarService.Data.Entities;

namespace CarService.Modules.Auth;

internal static class UserMapper
{
    public static UserDto ToDto(UserAccount user) =>
        new(user.Id, user.Login, user.FullName, user.Role, user.IsActive);
}
