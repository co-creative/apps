namespace Validator;

/// <summary>The check digits that Net.Code.Identifiers doesn't check. They expect only digits, and Iso97 also capitals.</summary>
public static class CheckDigits
{
    /// <summary>ISO 7064 mod 97-10, of a SEPA creditor identifier: the two digits after the first two letters.</summary>
    public static string Iso97(string prefix, string rest)
    {
        var remainder = 0;
        foreach (var c in rest + prefix + "00")
        {
            remainder = char.IsAsciiDigit(c) ? (remainder * 10 + (c - '0')) % 97 : (remainder * 100 + (c - 'A' + 10)) % 97;
        }

        return (98 - remainder).ToString("00");
    }

    /// <summary>The remainder by 97, with 97 instead of 0: an old Belgian account number.</summary>
    public static string Belgian97(string digits) => (long.Parse(digits) % 97 is var r and not 0 ? r : 97).ToString("00");

    /// <summary>The last digit of a payment card.</summary>
    public static char Luhn(string digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var value = (digits[^(i + 1)] - '0') * (i % 2 == 0 ? 2 : 1);
            sum += value > 9 ? value - 9 : value;
        }

        return (char)('0' + (10 - sum % 10) % 10);
    }
}
