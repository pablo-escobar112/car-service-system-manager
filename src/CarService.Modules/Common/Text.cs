namespace CarService.Modules.Common;

internal static class Text
{
    public static string Clean(string? value) => (value ?? string.Empty).Trim();

    public static string? CleanOrNull(string? value)
    {
        var cleaned = Clean(value);
        return cleaned.Length == 0 ? null : cleaned;
    }

    public static string NormalizePlate(string? value) => Clean(value).ToUpperInvariant();
}
