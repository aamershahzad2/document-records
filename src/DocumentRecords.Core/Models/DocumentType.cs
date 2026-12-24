namespace DocumentRecords.Core.Models;

public enum DocumentType
{
    Passport,
    NationalIdCard,
    ResidencePermit,
    Visa,
    DrivingLicence,
    Other
}

public static class DocumentTypeNames
{
    public static string ToDisplay(this DocumentType type) => type switch
    {
        DocumentType.Passport => "Passport",
        DocumentType.NationalIdCard => "National ID card",
        DocumentType.ResidencePermit => "Residence permit",
        DocumentType.Visa => "Visa",
        DocumentType.DrivingLicence => "Driving licence",
        _ => "Other document"
    };

    /// <summary>Common ID names, used as a hint in the editor.</summary>
    public static string? LocalName(DocumentType type, string? country) =>
        (type, country?.Trim().ToLowerInvariant()) switch
        {
            (DocumentType.NationalIdCard, "pakistan") => "CNIC / NICOP (format 12345-1234567-1)",
            (DocumentType.NationalIdCard, "germany") => "Personalausweis",
            (DocumentType.ResidencePermit, "germany") => "Aufenthaltstitel (eAT)",
            (DocumentType.Passport, "germany") => "Reisepass",
            _ => null
        };
}
