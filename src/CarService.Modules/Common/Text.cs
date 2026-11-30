namespace CarService.Modules.Common;

internal static class Text
{
    public static string Clean(string? value) => (value ?? string.Empty).Trim();

    public static string? CleanOrNull(string? value)
    {
        var cleaned = Clean(value);
        return cleaned.Length == 0 ? null : cleaned;
    }

    private const string LatinLetters = "ABEKMHOPCTYX";
    private const string CyrillicLetters = "АВЕКМНОРСТУХ";

    public static string NormalizePlate(string? value)
    {
        var upper = Clean(value).ToUpperInvariant().ToCharArray();
        for (var i = 0; i < upper.Length; i++)
        {
            var index = LatinLetters.IndexOf(upper[i]);
            if (index >= 0)
            {
                upper[i] = CyrillicLetters[index];
            }
        }

        return new string(upper);
    }
}
