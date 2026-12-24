using DocumentRecords.Core.Models;
using DocumentRecords.Core.Services;
using Xunit;

namespace DocumentRecords.Tests;

public class DocumentTextParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);
    private static ScannedFields Parse(string text) => DocumentTextParser.Parse(text, Today);

    [Fact]
    public void Pakistani_passport_from_mrz_and_printed_issue_date()
    {
        var r = Parse("""
            ISLAMIC REPUBLIC OF PAKISTAN
            PASSPORT
            Surname
            KHAN
            Given Names
            BILAL HUSSAIN
            Citizenship Number
            35202-1234567-1
            Date of Birth
            01 JAN 1987
            Date of Issue
            15 JUN 2022
            Date of Expiry
            14 JUN 2032
            P<PAKKHAN<<BILAL<HUSSAIN<<<<<<<<<<<<<<<<<<<<
            AB12345671PAK8701015M32061463520212345671<<12
            """);
        Assert.True(r.FromMrz);
        Assert.Equal(DocumentType.Passport, r.Type);
        Assert.Equal("Pakistan", r.Country);
        Assert.Equal("Bilal Hussain Khan", r.HolderName);
        Assert.Equal("AB1234567", r.DocumentNumber);
        Assert.Equal(new DateOnly(2032, 6, 14), r.ExpiryDate);
        Assert.Equal(new DateOnly(2022, 6, 15), r.IssueDate);
        Assert.Equal(new DateOnly(1987, 1, 1), r.BirthDate);
    }

    [Fact]
    public void Mrz_survives_ocr_noise()
    {
        // Spaces inside the lines, « for <<, and S read for 5 in the number.
        var r = Parse("""
            P<PAK KHAN«BILAL<HUSSAIN«««<<<<<<<<<<<<<<<<<
            AB1234S671 PAK 8701015M 3206146 3520212345671<<12
            """);
        Assert.Equal("AB1234567", r.DocumentNumber);
        Assert.Equal(new DateOnly(2032, 6, 14), r.ExpiryDate);
        Assert.Equal("Bilal Hussain Khan", r.HolderName);
    }

    [Fact]
    public void German_id_card_back_td1()
    {
        var r = Parse("""
            Anschrift/Address/Adresse
            51147 KÖLN
            Datum/Date/Date
            01.11.2010
            Behörde/Authority/Autorité
            STADT KÖLN
            IDD<<T220001293<<<<<<<<<<<<<<<
            6408125<2010315D<<<<<<<<<<<<<4
            MUSTERMANN<<ERIKA<<<<<<<<<<<<<
            """);
        Assert.True(r.FromMrz);
        Assert.Equal(DocumentType.NationalIdCard, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("Erika Mustermann", r.HolderName);
        Assert.Equal("T22000129", r.DocumentNumber);
        Assert.Equal(new DateOnly(2020, 10, 31), r.ExpiryDate);
        Assert.Equal(new DateOnly(2010, 11, 1), r.IssueDate);
        Assert.Equal("STADT KÖLN", r.IssuingAuthority);
    }

    [Fact]
    public void Cnic_front_with_label_rows()
    {
        var r = Parse("""
            PAKISTAN
            National Identity Card
            ISLAMIC REPUBLIC OF PAKISTAN
            Name
            Bilal Hussain
            Father Name
            Tariq Hussain
            Gender Country of Stay
            M Pakistan
            Identity Number Date of Birth
            35202-1234567-1 01.01.1987
            Date of Issue Date of Expiry
            15.01.2017 14.01.2027
            """);
        Assert.False(r.FromMrz);
        Assert.Equal(DocumentType.NationalIdCard, r.Type);
        Assert.Equal("Pakistan", r.Country);
        Assert.Equal("Bilal Hussain", r.HolderName);
        Assert.Equal("35202-1234567-1", r.DocumentNumber);
        Assert.Equal(new DateOnly(2017, 1, 15), r.IssueDate);
        Assert.Equal(new DateOnly(2027, 1, 14), r.ExpiryDate);
        Assert.Equal(new DateOnly(1987, 1, 1), r.BirthDate);
    }

    [Fact]
    public void Cnic_front_with_labels_split_over_lines()
    {
        var r = Parse("""
            PAKISTAN National Identity Card
            Name
            BILAL HUSSAIN
            Identity Number
            35202 1234567 1
            Date of Issue
            Date of Expiry
            15.O1.2017
            14.01.2027
            """);
        Assert.Equal("Bilal Hussain", r.HolderName);
        Assert.Equal("35202-1234567-1", r.DocumentNumber);
        Assert.Equal(new DateOnly(2017, 1, 15), r.IssueDate);
        Assert.Equal(new DateOnly(2027, 1, 14), r.ExpiryDate);
    }

    [Fact]
    public void German_id_card_front()
    {
        var r = Parse("""
            BUNDESREPUBLIK DEUTSCHLAND
            PERSONALAUSWEIS
            IDENTITY CARD
            L01X00T47
            Name/Surname/Nom
            MUSTERMANN
            Geburtsname/Name at birth/Nom de naissance
            GABLER
            Vornamen/Given names/Prénoms
            ERIKA
            Geburtstag/Date of birth/Date de naissance
            12.08.1983
            Staatsangehörigkeit/Nationality/Nationalité
            DEUTSCH
            Gültig bis/Date of expiry/Date d'expiration
            01.03.2031
            """);
        Assert.Equal(DocumentType.NationalIdCard, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("Erika Mustermann", r.HolderName);
        Assert.Equal("L01X00T47", r.DocumentNumber);
        Assert.Equal(new DateOnly(2031, 3, 1), r.ExpiryDate);
        Assert.Null(r.IssueDate);
        Assert.Equal(new DateOnly(1983, 8, 12), r.BirthDate);
    }

    [Fact]
    public void Unlabelled_dates_are_sorted_out_by_age()
    {
        var r = Parse("""
            PAKISTAN
            35202-1234567-1
            01.01.1987 15.01.2017 14.01.2027
            """);
        Assert.Equal(new DateOnly(2027, 1, 14), r.ExpiryDate);
        Assert.Equal(new DateOnly(2017, 1, 15), r.IssueDate);
    }

    [Fact]
    public void Same_line_labels()
    {
        var r = Parse("Residence permit\nDate of issue: 03/04/2023   Valid until: 02/04/2026\nName: Bilal Hussain");
        Assert.Equal(DocumentType.ResidencePermit, r.Type);
        Assert.Equal(new DateOnly(2023, 4, 3), r.IssueDate);
        Assert.Equal(new DateOnly(2026, 4, 2), r.ExpiryDate);
        Assert.Equal("Bilal Hussain", r.HolderName);
    }

    [Fact]
    public void Random_text_finds_nothing()
    {
        var r = Parse("Hello world\nThis is a shopping list\nmilk eggs bread");
        Assert.Equal(0, r.Count);
        Assert.False(r.FromMrz);
    }
}

public class MrzToleranceTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);
    private static ScannedFields Parse(string text) => DocumentTextParser.Parse(text, Today);

    [Fact]
    public void German_passport_with_dropped_fillers()
    {
        // OCR has dropped most of the < characters and split nothing else.
        var r = Parse("""
            REISEPASS / PASSPORT
            P<DMUSTERMANN<<ERIKA
            C01X00T478D8308126F3103016<00
            """);
        Assert.True(r.FromMrz);
        Assert.Equal(DocumentType.Passport, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("C01X00T47", r.DocumentNumber);
        Assert.Equal(new DateOnly(2031, 3, 1), r.ExpiryDate);
        Assert.Equal("Erika Mustermann", r.HolderName);
    }

    [Fact]
    public void Passport_with_fillers_read_as_K_and_spaces()
    {
        var r = Parse("""
            P<PAKKHAN<<BILAL<HUSSAINKKKKKKKKKKKKKKKKKKKK
            AB1234567 1 PAK 870101 5 M 320614 6 3520212345671 < 9 0
            """);
        Assert.Equal("AB1234567", r.DocumentNumber);
        Assert.Equal("Pakistan", r.Country);
        Assert.Equal(new DateOnly(2032, 6, 14), r.ExpiryDate);
        Assert.Equal("Bilal Hussain Khan", r.HolderName);
    }

    [Fact]
    public void German_residence_permit_back()
    {
        var r = Parse("""
            AUFENTHALTSTITEL
            Ausstellende Behörde
            AUSLÄNDERBEHÖRDE KÖLN
            ARD<<Y000012346<<<<<<<<<<<<<<<
            8701015M3103016PAK<<<<<<<<<<<6
            KHAN<<BILAL<HUSSAIN<<<<<<<<<<<
            """);
        Assert.True(r.FromMrz);
        Assert.Equal(DocumentType.ResidencePermit, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("Y00001234", r.DocumentNumber);
        Assert.Equal(new DateOnly(2031, 3, 1), r.ExpiryDate);
        Assert.Equal("Bilal Hussain Khan", r.HolderName);
        Assert.Equal("AUSLÄNDERBEHÖRDE KÖLN", r.IssuingAuthority);
    }

    [Fact]
    public void Id_card_with_dropped_fillers_in_every_line()
    {
        var r = Parse("""
            IDDLZ6311T475
            8308126<3103016D6
            MUSTERMANN<<ERIKA
            """);
        Assert.Equal(DocumentType.NationalIdCard, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("LZ6311T47", r.DocumentNumber);
        Assert.Equal(new DateOnly(2031, 3, 1), r.ExpiryDate);
        Assert.Equal("Erika Mustermann", r.HolderName);
    }

    [Fact]
    public void Residence_permit_front()
    {
        var r = Parse("""
            BUNDESREPUBLIK DEUTSCHLAND
            AUFENTHALTSTITEL
            Y00001234
            NAME
            KHAN
            VORNAMEN
            BILAL HUSSAIN
            GÜLTIG BIS
            01.03.2031
            ART DES TITELS
            NIEDERLASSUNGSERLAUBNIS
            """);
        Assert.Equal(DocumentType.ResidencePermit, r.Type);
        Assert.Equal("Germany", r.Country);
        Assert.Equal("Y00001234", r.DocumentNumber);
        Assert.Equal(new DateOnly(2031, 3, 1), r.ExpiryDate);
        Assert.Equal("Bilal Hussain Khan", r.HolderName);
    }
}
