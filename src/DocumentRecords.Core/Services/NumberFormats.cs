using System.Text.RegularExpressions;
using DocumentRecords.Core.Models;

namespace DocumentRecords.Core.Services;

public static partial class NumberFormats
{
    public record Rule(string Description, Regex Pattern);

    /// <summary>Known number formats. Null when there is no rule for this type and country.</summary>
    public static Rule? For(DocumentType type, string? country) =>
        (type, Normalize(country)) switch
        {
            (DocumentType.NationalIdCard, "pakistan") => new("12345-1234567-1", Cnic()),
            (DocumentType.Passport, "pakistan") => new("2 letters + 7 digits, e.g. AB1234567", PkPassport()),
            (DocumentType.NationalIdCard, "germany") => new("9 letters/digits, e.g. L01X00T47", German()),
            (DocumentType.Passport, "germany") => new("9 letters/digits, e.g. C01X00T47", German()),
            _ => null
        };

    /// <summary>true = matches, false = does not match, null = no rule or empty.</summary>
    public static bool? Check(DocumentType type, string? country, string? number)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        var rule = For(type, country);
        return rule?.Pattern.IsMatch(Tidy(type, country, number));
    }

    /// <summary>Upper-cases and, for a CNIC typed as 13 digits, inserts the dashes.</summary>
    public static string Tidy(DocumentType type, string? country, string number)
    {
        var n = number.Trim().ToUpperInvariant();
        if (type == DocumentType.NationalIdCard && Normalize(country) == "pakistan")
        {
            var digits = new string(n.Where(char.IsDigit).ToArray());
            if (digits.Length == 13 && n.All(c => char.IsDigit(c) || c is '-' or ' '))
                return $"{digits[..5]}-{digits[5..12]}-{digits[12]}";
        }
        return n.Replace(" ", "");
    }

    private static string Normalize(string? country) => country?.Trim().ToLowerInvariant() ?? "";

    [GeneratedRegex(@"^\d{5}-\d{7}-\d$")] private static partial Regex Cnic();
    [GeneratedRegex(@"^[A-Z]{2}\d{7}$")] private static partial Regex PkPassport();
    [GeneratedRegex(@"^[CFGHJKLMNPRTVWXYZ0-9]{9}$")] private static partial Regex German();
}
