using CarService.Contracts;
using CarService.Modules.Common;

namespace CarService.Modules.Auth;

internal static class UserValidation
{
    public static string? Check(CreateUserRequest request)
    {
        var login = Text.Clean(request.Login);
        if (login.Length < 3 || login.Length > 64 || login.Any(c => !char.IsLetterOrDigit(c) && c != '_' && c != '.'))
        {
            return "Логин: от 3 символов, только буквы, цифры, точка и подчёркивание";
        }

        if (Text.Clean(request.FullName).Length == 0)
        {
            return "Укажите имя пользователя";
        }

        if (request.Password is null || request.Password.Length < AuthService.MinPasswordLength)
        {
            return $"Пароль должен быть не короче {AuthService.MinPasswordLength} символов";
        }

        return null;
    }
}
