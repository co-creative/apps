using System.Globalization;

namespace PayQr;

/// <summary>Amounts and dates as people in Belgium write them.</summary>
public static class Format
{
    private static readonly NumberFormatInfo Numbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    public static string Amount(decimal amount) => amount.ToString("N2", Numbers);

    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>Reads 1.234,56 and 1,234.56, and an amount without cents.</summary>
    public static bool TryParseAmount(string text, out decimal amount)
    {
        var digits = text.Replace("€", "").Replace("EUR", "", StringComparison.OrdinalIgnoreCase).Replace(" ", "").Replace("\u00a0", "");
        var separator = digits.LastIndexOfAny([',', '.']);

        // One or two digits after the last separator are cents; three are thousands.
        if (separator >= 0 && digits.Length - separator - 1 is 1 or 2)
        {
            digits = digits[..separator].Replace(".", "").Replace(",", "") + "." + digits[(separator + 1)..];
        }
        else
        {
            digits = digits.Replace(".", "").Replace(",", "");
        }

        return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
    }
}
