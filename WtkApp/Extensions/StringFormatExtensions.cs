namespace WtkApp.Extensions;

using System.Globalization;

public static class StringFormatExtensions
{
    public static bool TryNormalizeByFormat(this string? rawInput, string? format, out string normalized)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(format))
        {
            normalized = rawInput?.Trim() ?? string.Empty;
            return true;
        }

        var trimmed = rawInput?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return true;
        }

        var separatorIndex = format.IndexOfAny(new[] { ',', '.' });
        var integerDigits = separatorIndex >= 0
            ? format[..separatorIndex].Count(c => c == '0')
            : format.Count(c => c == '0');
        var fractionDigits = separatorIndex >= 0
            ? format[(separatorIndex + 1)..].Count(c => c == '0')
            : 0;

        if (integerDigits <= 0)
        {
            return false;
        }

        var normalizedInput = trimmed.Replace('.', ',');
        var parts = normalizedInput.Split(',', StringSplitOptions.None);
        if (parts.Length > 2)
        {
            return false;
        }

        var integerPart = parts[0];
        var fractionPart = parts.Length == 2 ? parts[1] : string.Empty;

        if (string.IsNullOrWhiteSpace(integerPart))
        {
            integerPart = "0";
        }

        if (!integerPart.All(char.IsDigit) || !fractionPart.All(char.IsDigit))
        {
            return false;
        }

        if (fractionPart.Length > fractionDigits)
        {
            return false;
        }

        if (integerPart.Length < integerDigits)
        {
            integerPart = integerPart.PadLeft(integerDigits, '0');
        }

        if (fractionDigits == 0)
        {
            normalized = integerPart;
            return true;
        }

        fractionPart = fractionPart.PadRight(fractionDigits, '0');
        normalized = $"{integerPart},{fractionPart}";
        return true;
    }

    public static bool TryParseNormalizedDecimal(this string? normalizedInput, out decimal value)
    {
        value = 0m;

        var trimmed = normalizedInput?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        var normalized = trimmed.Replace('.', ',');
        var parsed = decimal.TryParse(
            normalized,
            NumberStyles.Number,
            CultureInfo.GetCultureInfo("de-DE"),
            out value);

        if (!parsed)
        {
            return false;
        }

        value = Math.Clamp(value, 0m, 20m);
        return true;
    }

    public static string FormatByFormatPattern(this decimal value, string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return value.ToString(CultureInfo.GetCultureInfo("de-DE"));
        }

        return value.ToString(format, CultureInfo.GetCultureInfo("de-DE"));
    }
}