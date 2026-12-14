namespace CarService.Modules.Common;

/// <summary>Централизованная проверка наличия авторизованного пользователя в сервисах модулей.</summary>
internal static class Access
{
    public const string NotSignedInMessage = "Требуется вход в систему";

    public static bool IsSignedIn(this ISessionContext session) => session.CurrentUser is not null;

    public static OperationResult<T> NotSignedIn<T>() => OperationResult<T>.Fail(ErrorCodes.Unauthorized, NotSignedInMessage);

    public static OperationResult NotSignedIn() => OperationResult.Fail(ErrorCodes.Unauthorized, NotSignedInMessage);
}
