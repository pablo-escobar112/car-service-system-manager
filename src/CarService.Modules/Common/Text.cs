namespace CarService.Modules.Common;

internal static class Text
{
    public const decimal MaxMoney = 1_000_000m;
    public const int MaxQuantity = 10_000;

    public static string Clean(string? value) => (value ?? string.Empty).Trim();

    public static string? CleanOrNull(string? value)
    {
        var cleaned = Clean(value);
        return cleaned.Length == 0 ? null : cleaned;
    }

    public static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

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

    /// <summary>Формат российского номера: буква, три цифры, две буквы, код региона из двух или трёх цифр.</summary>
    public static bool IsValidPlate(string normalizedPlate)
    {
        if (normalizedPlate.Length is not (8 or 9))
        {
            return false;
        }

        return CyrillicLetters.Contains(normalizedPlate[0])
            && normalizedPlate.Skip(1).Take(3).All(char.IsAsciiDigit)
            && CyrillicLetters.Contains(normalizedPlate[4])
            && CyrillicLetters.Contains(normalizedPlate[5])
            && normalizedPlate.Skip(6).All(char.IsAsciiDigit);
    }

    /// <summary>ФИО: буквы, пробелы, дефис и точка, от 3 до 128 символов.</summary>
    public static bool IsValidPersonName(string name) =>
        name.Length is >= 3 and <= 128
        && name.Any(char.IsLetter)
        && name.All(c => char.IsLetter(c) || c is ' ' or '-' or '.');

    /// <summary>
    /// Приводит телефон к виду +79051112233. Возвращает null, если в номере есть недопустимые символы
    /// или количество цифр не от 10 до 15.
    /// </summary>
    public static string? NormalizePhone(string? value)
    {
        var cleaned = Clean(value);
        if (cleaned.Length == 0 || cleaned.Length > 32)
        {
            return null;
        }

        if (cleaned.Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-' or '(' or ')' or '+')) || cleaned.LastIndexOf('+') > 0)
        {
            return null;
        }

        var digits = new string(cleaned.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 10 or > 15)
        {
            return null;
        }

        var international = cleaned.StartsWith('+');
        if (!international && digits.Length == 11 && digits[0] == '8')
        {
            digits = "7" + digits[1..];
        }
        else if (!international && digits.Length == 10)
        {
            digits = "7" + digits;
        }

        return "+" + digits;
    }

    public static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
}
