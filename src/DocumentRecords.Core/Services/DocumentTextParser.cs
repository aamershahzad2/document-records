using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentRecords.Core.Models;

namespace DocumentRecords.Core.Services;

/// <summary>Details read from the text of a document photo. Every field is optional.</summary>
public sealed record ScannedFields
{
    public DocumentType? Type { get; init; }
    public string? Country { get; init; }
    public string? HolderName { get; init; }
    public string? DocumentNumber { get; init; }
    public DateOnly? IssueDate { get; init; }
    public DateOnly? ExpiryDate { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? IssuingAuthority { get; init; }
    /// <summary>True when the machine-readable zone (the lines with &lt;&lt;&lt;) was found and checked.</summary>
    public bool FromMrz { get; init; }

    /// <summary>Number of form fields this result can fill (birth date is not a form field).</summary>
    public int Count =>
        (Type is null ? 0 : 1) + (Country is null ? 0 : 1) + (HolderName is null ? 0 : 1) + (DocumentNumber is null ? 0 : 1) +
        (IssueDate is null ? 0 : 1) + (ExpiryDate is null ? 0 : 1) + (IssuingAuthority is null ? 0 : 1);

    /// <summary>A score for picking the best of several readings (for example the same photo at different rotations).</summary>
    public int Score => Count + (FromMrz ? 5 : 0) + (ExpiryDate is null ? 0 : 2) + (DocumentNumber is null ? 0 : 2);
}

/// <summary>
/// Picks document details out of OCR text: the machine-readable zone of passports and ID cards (ICAO 9303, TD1/TD2/TD3),
/// Pakistani CNIC / NICOP fronts, German Personalausweis / Reisepass fronts, and labelled dates in English or German.
/// </summary>
public static partial class DocumentTextParser
{
    public static ScannedFields Parse(string text, DateOnly today)
    {
        var lines = (text ?? "").Replace("\r", "").Split('\n')
            .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

        var mrz = ParseMrz(lines, today);
        var plain = ParseText(lines, today, mrz);

        if (mrz is null) return plain;

        // The MRZ is check-digit verified, so it wins. The printed text only fills what the MRZ can't hold.
        // A name read from the MRZ without its << separator is one long word; the printed name is better then.
        var mrzName = mrz.HolderName is { } n && n.Contains(' ') ? n : null;
        return mrz with
        {
            IssueDate = plain.IssueDate is { } i && i != mrz.BirthDate && i != mrz.ExpiryDate && (mrz.ExpiryDate is not { } e || i < e) ? i : null,
            IssuingAuthority = plain.IssuingAuthority,
            HolderName = mrzName ?? plain.HolderName ?? mrz.HolderName,
            DocumentNumber = mrz.DocumentNumber ?? plain.DocumentNumber,
            Country = mrz.Country ?? plain.Country,
            // The printed title tells a residence permit from an ID card more reliably than a misread document code.
            Type = plain.Type == DocumentType.ResidencePermit ? plain.Type : mrz.Type ?? plain.Type
        };
    }

    // ───────────────────────── Machine-readable zone ─────────────────────────

    internal static string NormaliseMrzLine(string line)
    {
        var sb = new StringBuilder(line.Length);
        foreach (var ch in line.ToUpperInvariant())
        {
            switch (ch)
            {
                case '«': sb.Append("<<"); break;
                case '‹': case '＜': case '(': case '[': case '{': case 'く': sb.Append('<'); break;
                case ' ': case '\t': break;
                default:
                    if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '<') sb.Append(ch);
                    break;
            }
        }
        return sb.ToString();
    }

    private static bool IsMrzChar(char c) => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '<';

    private record struct DateBlock(int Pos, int Length, DateOnly Birth, DateOnly Expiry, bool Verified);

    /// <summary>
    /// Every MRZ format (TD1 ID cards and residence permits, TD2, TD3 passports) has the block
    /// "birth date, check digit, sex, expiry date, check digit". Its two check digits let us find it reliably anywhere in a line,
    /// even when OCR drops or misreads the &lt; fillers that would otherwise give fixed positions.
    /// </summary>
    private static IEnumerable<DateBlock> DateBlocks(string row, DateOnly today, bool strict)
    {
        for (int i = 0; i + 14 <= row.Length; i++)
        {
            foreach (var len in new[] { 15, 14 })
            {
                if (i + len > row.Length) continue;
                var s = row.Substring(i, len);
                var birth = FixDigits(s[..6]);
                var birthCheck = Digit(s[6]);
                var expiry = FixDigits(s.Substring(len - 7, 6));
                var expiryCheck = Digit(s[len - 1]);
                if (len == 15 && FixAlpha(s[7].ToString())[0] is not ('M' or 'F' or 'X' or '<' or 'K')) continue;
                if (!birth.All(char.IsDigit) || !expiry.All(char.IsDigit)) continue;
                if (MrzDate(birth, today, false) is not { } b || MrzDate(expiry, today, true) is not { } e) continue;
                var okB = Check(birth) == birthCheck;
                var okE = Check(expiry) == expiryCheck;
                if (strict ? okB && okE : (okB || okE) && len == 15 && s[7] is 'M' or 'F') yield return new(i, len, b, e, okB && okE);
            }
        }
    }

    private static ScannedFields? ParseMrz(List<string> lines, DateOnly today)
    {
        var rows = lines.Select(NormaliseMrzLine).ToList();
        foreach (var strict in new[] { true, false })
        {
            for (int r = 0; r < rows.Count; r++)
            {
                if (rows[r].Length < 14) continue;
                foreach (var block in DateBlocks(rows[r], today, strict))
                {
                    var result = block.Pos >= 8 ? TwoLineFormat(rows, r, block) : Td1Format(rows, r, block);
                    if (result is not null) return result;
                }
            }
        }
        return null;
    }

    /// <summary>TD3 passports and TD2: line 1 = code, issuer, names; line 2 = number, check, nationality, dates.</summary>
    private static ScannedFields? TwoLineFormat(List<string> rows, int r, DateBlock block)
    {
        var row = rows[r];
        var before = row[..block.Pos];

        // The number (up to 9 characters, then its check digit) comes just before the 1-3 letter nationality.
        string? number = null, nationality = null;
        // Longest number first: a short window can pass its check digit by chance.
        for (int numLen = 9; numLen >= 6 && number is null; numLen--)
        {
            for (int natLen = 3; natLen >= 0 && number is null; natLen--)
            {
                if (natLen > before.Length) continue;
                var end = before.Length - natLen;
                if (before[end..].Any(char.IsDigit)) continue;
                var start = end - 1 - numLen;
                if (start < 0) continue;
                var (value, ok) = FixNumber(before.Substring(start, numLen), Digit(before[end - 1]));
                if (ok && value.Any(char.IsDigit))
                {
                    number = value;
                    nationality = FixAlpha(before[end..]);
                }
            }
        }

        // Line 1 is the nearest line above that starts like an MRZ name line.
        string? line1 = null;
        for (int k = r - 1; k >= Math.Max(0, r - 3); k--)
        {
            var c = rows[k];
            if (c.Length >= 8 && FixAlpha(c[..1])[0] is 'P' or 'V' or 'I' or 'A' or 'C' && c.Count(IsMrzChar) == c.Length) { line1 = c; break; }
        }
        if (number is null && line1 is null) return null;

        var (type, country, names) = line1 is null ? (null, null, null) : ReadLine1(line1);
        return new ScannedFields
        {
            FromMrz = true,
            Type = type ?? DocumentType.Passport,
            Country = country ?? (nationality is null ? null : CountryFromCode(nationality)),
            HolderName = names is null ? null : NameFromMrz(names),
            DocumentNumber = number?.Replace("<", ""),
            BirthDate = block.Birth,
            ExpiryDate = block.Expiry
        };
    }

    /// <summary>TD1 cards (Personalausweis, eAT residence permit): line 1 = code, issuer, number; line 2 = dates; line 3 = names.</summary>
    private static ScannedFields? Td1Format(List<string> rows, int r, DateBlock block)
    {
        string? line1 = null;
        for (int k = r - 1; k >= Math.Max(0, r - 2); k--)
        {
            var c = rows[k];
            if (c.Length >= 10 && FixAlpha(c[..1])[0] is 'I' or 'A' or 'C') { line1 = c; break; }
        }
        string? line3 = null;
        for (int k = r + 1; k < Math.Min(rows.Count, r + 3); k++)
        {
            var c = rows[k];
            if (c.Length >= 4 && c.Count(char.IsLetter) >= 4 && !c.Any(char.IsDigit)) { line3 = c; break; }
        }
        if (line1 is null && line3 is null) return null;

        string? number = null;
        DocumentType? type = null;
        string? country = null;
        if (line1 is not null)
        {
            (type, country, _) = ReadLine1(line1);
            // Normally at position 5; one or two dropped < move it left.
            foreach (var start in new[] { 5, 4, 3, 6, 2, 7 })
            {
                if (start + 10 > line1.Length) continue;
                var (value, ok) = FixNumber(line1.Substring(start, 9), Digit(line1[start + 9]));
                if (ok && value.Count(char.IsDigit) >= 2 && !value.Contains('<')) { number = value; break; }
            }
        }
        var nationality = block.Pos + block.Length + 3 <= rows[r].Length ? FixAlpha(rows[r].Substring(block.Pos + block.Length, 3)) : "";

        return new ScannedFields
        {
            FromMrz = true,
            Type = type ?? DocumentType.NationalIdCard,
            Country = country ?? CountryFromCode(nationality),
            HolderName = line3 is null ? null : NameFromMrz(line3),
            DocumentNumber = number,
            BirthDate = block.Birth,
            ExpiryDate = block.Expiry
        };
    }

    /// <summary>Reads the document code and issuing country from the start of MRZ line 1, and returns what follows (the names on TD2/TD3).</summary>
    private static (DocumentType? Type, string? Country, string? Names) ReadLine1(string line1)
    {
        var code = FixAlpha(line1[..Math.Min(2, line1.Length)]);
        foreach (var offset in new[] { 2, 1 })
        {
            if (line1.Length <= offset) continue;
            var s = FixAlpha(line1[offset..]).TrimStart('<');
            foreach (var key in CountryCodes.Keys.OrderByDescending(k => k.Length))
            {
                if (!s.StartsWith(key, StringComparison.Ordinal)) continue;
                // "D" alone must be followed by < (or nothing it could be confused with) to count as Germany.
                if (key.Length == 1 && s.Length > 1 && s[1] != '<' && offset == 2 && !code.StartsWith('I') && !code.StartsWith('A')) continue;
                var rest = s[key.Length..].TrimStart('<');
                return (TypeFromCode(offset == 1 ? code[..1] : code, CountryCodes[key]), CountryCodes[key], rest);
            }
        }
        return (TypeFromCode(code, null), null, line1.Length > 5 ? line1[5..] : null);
    }

    private static DocumentType? TypeFromCode(string code, string? country) => code switch
    {
        ['P', ..] => DocumentType.Passport,
        ['V', ..] => DocumentType.Visa,
        "AR" or "IR" or "RP" or "AT" => DocumentType.ResidencePermit,
        ['A', ..] => DocumentType.ResidencePermit,
        ['I', ..] or ['C', ..] => DocumentType.NationalIdCard,
        _ => null
    };

    /// <summary>Tries the number as read, then with letters/digits that OCR often confuses swapped, until the check digit fits.</summary>
    private static (string value, bool ok) FixNumber(string number, int check)
    {
        if (check < 0) return (number, false);
        if (Check(number) == check) return (number, true);
        var swaps = new Dictionary<char, char> { ['O'] = '0', ['0'] = 'O', ['I'] = '1', ['1'] = 'I', ['S'] = '5', ['5'] = 'S', ['B'] = '8', ['8'] = 'B', ['Z'] = '2', ['2'] = 'Z', ['D'] = '0', ['G'] = '6', ['Q'] = '0' };
        var chars = number.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (!swaps.TryGetValue(chars[i], out var alt)) continue;
            var keep = chars[i];
            chars[i] = alt;
            var candidate = new string(chars);
            if (Check(candidate) == check) return (candidate, true);
            chars[i] = keep;
        }
        return (number, false);
    }

    internal static int Check(string s)
    {
        int[] weights = [7, 3, 1];
        int sum = 0;
        for (int i = 0; i < s.Length; i++)
        {
            var c = s[i];
            int v = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'A' and <= 'Z' => c - 'A' + 10,
                '<' => 0,
                _ => -1000
            };
            if (v < 0) return -1;
            sum += v * weights[i % 3];
        }
        return sum % 10;
    }

    private static int Digit(char c)
    {
        var d = FixDigits(c.ToString())[0];
        if (d is >= '0' and <= '9') return d - '0';
        return c == '<' ? 0 : -1;
    }

    private static string FixDigits(string s) => new(s.Select(c => c switch
    {
        'O' or 'D' or 'Q' or 'U' => '0',
        'I' or 'L' or 'T' => '1',
        'Z' => '2',
        'S' => '5',
        'G' => '6',
        'B' => '8',
        _ => c
    }).ToArray());

    private static string FixAlpha(string s) => new(s.Select(c => c switch
    {
        '0' => 'O',
        '1' => 'I',
        '2' => 'Z',
        '5' => 'S',
        '6' => 'G',
        '8' => 'B',
        _ => c
    }).ToArray());

    private static DateOnly? MrzDate(string yymmdd, DateOnly today, bool isExpiry)
    {
        if (!int.TryParse(yymmdd, NumberStyles.None, CultureInfo.InvariantCulture, out _) || yymmdd.Length != 6) return null;
        int yy = int.Parse(yymmdd[..2]), mm = int.Parse(yymmdd.Substring(2, 2)), dd = int.Parse(yymmdd.Substring(4, 2));
        int century = 2000;
        if (isExpiry) { if (2000 + yy > today.Year + 30) century = 1900; }
        else if (2000 + yy > today.Year) century = 1900;
        return SafeDate(century + yy, mm, dd);
    }

    private static string? NameFromMrz(string field)
    {
        var f = FixAlpha(field);
        var parts = f.Split("<<", 2);
        var surname = TrimFiller(parts[0]);
        var given = parts.Length > 1 ? TrimFiller(parts[1].Split("<<")[0]) : "";
        var name = $"{given} {surname}".Trim();
        return name.Length >= 2 ? TitleCase(name) : null;
    }

    private static string TrimFiller(string s)
    {
        // OCR sometimes turns the trailing <<<< filler into K, C or L.
        s = FillerTail().Replace(s, "");
        return string.Join(' ', s.Split('<', StringSplitOptions.RemoveEmptyEntries));
    }

    [GeneratedRegex("[<KCL]{3,}$")] private static partial Regex FillerTail();

    private static readonly Dictionary<string, string> CountryCodes = new()
    {
        ["PAK"] = "Pakistan", ["D"] = "Germany", ["DEU"] = "Germany", ["GBR"] = "United Kingdom", ["ARE"] = "United Arab Emirates",
        ["SAU"] = "Saudi Arabia", ["EUE"] = "European Union", ["USA"] = "United States", ["CAN"] = "Canada", ["FRA"] = "France",
        ["ITA"] = "Italy", ["ESP"] = "Spain", ["NLD"] = "Netherlands", ["AUT"] = "Austria", ["CHE"] = "Switzerland", ["BEL"] = "Belgium",
        ["IND"] = "India", ["TUR"] = "Turkey", ["AFG"] = "Afghanistan", ["BGD"] = "Bangladesh", ["CHN"] = "China", ["QAT"] = "Qatar",
        ["OMN"] = "Oman", ["KWT"] = "Kuwait", ["BHR"] = "Bahrain", ["POL"] = "Poland", ["SWE"] = "Sweden", ["IRL"] = "Ireland"
    };

    private static string? CountryFromCode(string code) => CountryCodes.GetValueOrDefault(code.Trim('<'));

    // ───────────────────────── Printed text ─────────────────────────

    private enum DateLabel { None, Issue, Expiry, Birth }

    private static readonly (string Text, DateLabel Kind)[] DateLabels =
    [
        ("date of issue", DateLabel.Issue), ("issue date", DateLabel.Issue), ("date of iss", DateLabel.Issue), ("issued on", DateLabel.Issue),
        ("ausstellungsdatum", DateLabel.Issue), ("ausgestellt am", DateLabel.Issue), ("datum der ausstellung", DateLabel.Issue),
        ("datum/date", DateLabel.Issue), ("date de délivrance", DateLabel.Issue), ("date de delivrance", DateLabel.Issue), ("date of issuance", DateLabel.Issue),
        ("date of expiry", DateLabel.Expiry), ("date of exp", DateLabel.Expiry), ("expiry date", DateLabel.Expiry), ("expiry", DateLabel.Expiry),
        ("expires", DateLabel.Expiry), ("expiration", DateLabel.Expiry), ("valid until", DateLabel.Expiry), ("valid till", DateLabel.Expiry),
        ("valid thru", DateLabel.Expiry), ("gültig bis", DateLabel.Expiry), ("gultig bis", DateLabel.Expiry), ("giiltig bis", DateLabel.Expiry),
        ("date d'expiration", DateLabel.Expiry), ("valable jusqu", DateLabel.Expiry),
        ("date of birth", DateLabel.Birth), ("birth", DateLabel.Birth), ("geburtstag", DateLabel.Birth), ("geburtsdatum", DateLabel.Birth),
        ("date de naissance", DateLabel.Birth), ("dob", DateLabel.Birth)
    ];

    private static readonly Dictionary<string, int> Months = new()
    {
        ["JAN"] = 1, ["FEB"] = 2, ["MAR"] = 3, ["MÄR"] = 3, ["MRZ"] = 3, ["APR"] = 4, ["MAY"] = 5, ["MAI"] = 5, ["JUN"] = 6, ["JUL"] = 7,
        ["AUG"] = 8, ["SEP"] = 9, ["OCT"] = 10, ["OKT"] = 10, ["NOV"] = 11, ["DEC"] = 12, ["DEZ"] = 12
    };

    [GeneratedRegex(@"(?<!\d)(\d{1,2})\s?[./\-]\s?(\d{1,2})\s?[./\-]\s?((?:19|20)\d{2})(?!\d)")] private static partial Regex NumericDate();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})\s(\d{2})\s((?:19|20)\d{2})(?!\d)")] private static partial Regex SpacedDate();
    [GeneratedRegex(@"(?<!\d)((?:19|20)\d{2})-(\d{2})-(\d{2})(?!\d)")] private static partial Regex IsoDate();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})\s*([A-ZÄ]{3})[A-ZÄ]*\.?(?:\s*/\s*[A-ZÄ]{3,}\.?)?\s*((?:19|20)\d{2}|\d{2})(?!\d)", RegexOptions.IgnoreCase)] private static partial Regex NamedDate();
    [GeneratedRegex(@"(?<!\d)(\d{5})\s?[-–\s]\s?(\d{7})\s?[-–\s]\s?(\d)(?!\d)")] private static partial Regex CnicDashed();
    [GeneratedRegex(@"(?<!\d)(\d{13})(?!\d)")] private static partial Regex CnicPlain();
    [GeneratedRegex(@"\b([A-Z]{2}\d{7})\b")] private static partial Regex PakPassport();
    [GeneratedRegex(@"\b([CFGHJKLMNPRTVWXYZ][CFGHJKLMNPRTVWXYZ0-9]{8})\b")] private static partial Regex GermanNumber();

    private record struct FoundDate(DateOnly Date, int Line, int Pos);

    /// <summary>Finds dates in a line, OCR-tolerant for O/0 and l/1 inside digit groups.</summary>
    private static List<(DateOnly Date, int Pos)> DatesIn(string line, DateOnly today)
    {
        var found = new List<(DateOnly, int)>();
        var fixedLine = OcrDigitFix().Replace(line, m => FixDigits(m.Value.ToUpperInvariant()));
        foreach (Match m in NumericDate().Matches(fixedLine))
            if (SafeDate(int.Parse(m.Groups[3].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value)) is { } d) found.Add((d, m.Index));
        foreach (Match m in SpacedDate().Matches(fixedLine))
            if (!found.Any(f => Math.Abs(f.Item2 - m.Index) < 3) &&
                SafeDate(int.Parse(m.Groups[3].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value)) is { } d) found.Add((d, m.Index));
        foreach (Match m in IsoDate().Matches(fixedLine))
            if (SafeDate(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) is { } d) found.Add((d, m.Index));
        foreach (Match m in NamedDate().Matches(line))
        {
            if (!Months.TryGetValue(m.Groups[2].Value.ToUpperInvariant(), out var month)) continue;
            var y = int.Parse(m.Groups[3].Value);
            if (y < 100) y += 2000 + y > today.Year + 30 ? 1900 : 2000;
            if (SafeDate(y, month, int.Parse(m.Groups[1].Value)) is { } d) found.Add((d, m.Index));
        }
        return found.OrderBy(f => f.Item2).ToList();
    }

    // Digit groups with a stray O, o, l or I in them, e.g. "O1.O3.2O3O".
    [GeneratedRegex(@"(?<![A-Za-z])[0-9OoIl]{1,4}(?=[./\-][0-9OoIl])|(?<=[./\-])[0-9OoIl]{1,4}(?![A-Za-z])")] private static partial Regex OcrDigitFix();

    private static DateLabel LabelAt(string lower, out int index, int from = 0)
    {
        index = -1;
        var best = DateLabel.None;
        foreach (var (text, kind) in DateLabels)
        {
            var i = lower.IndexOf(text, from, StringComparison.Ordinal);
            if (i >= 0 && (index < 0 || i < index)) { index = i; best = kind; }
        }
        return best;
    }

    private static List<(DateLabel Kind, int Pos)> LabelsIn(string line)
    {
        var lower = line.ToLowerInvariant();
        var result = new List<(DateLabel, int)>();
        int from = 0;
        while (from < lower.Length)
        {
            var kind = LabelAt(lower, out var at, from);
            if (kind == DateLabel.None) break;
            result.Add((kind, at));
            // Skip past the matched label text.
            var len = DateLabels.Where(l => l.Kind == kind && lower.IndexOf(l.Text, at, StringComparison.Ordinal) == at).Max(l => l.Text.Length);
            from = at + len;
        }
        // "Gültig bis/Date of expiry/Date d'expiration" is one label in three languages.
        return result.Where((l, i) => i == 0 || result[i - 1].Item1 != l.Item1).ToList();
    }

    private static ScannedFields ParseText(List<string> lines, DateOnly today, ScannedFields? mrz)
    {
        var all = string.Join('\n', lines);
        var upper = all.ToUpperInvariant();

        var country = DetectCountry(upper);
        var type = DetectType(upper);

        // Dates: assign labelled dates first (label on the same line, or a row of labels with the values on the next line).
        DateOnly? issue = null, expiry = null, birth = null;
        var used = new HashSet<(int, int)>();
        var allDates = new List<FoundDate>();
        var datesByLine = new List<List<(DateOnly Date, int Pos)>>();
        for (int i = 0; i < lines.Count; i++)
        {
            var ds = DatesIn(lines[i], today);
            datesByLine.Add(ds);
            allDates.AddRange(ds.Select(d => new FoundDate(d.Date, i, d.Pos)));
        }

        void Assign(DateLabel kind, DateOnly d)
        {
            switch (kind)
            {
                case DateLabel.Issue: issue ??= d; break;
                case DateLabel.Expiry: expiry ??= d; break;
                case DateLabel.Birth: birth ??= d; break;
            }
        }

        for (int i = 0; i < lines.Count; i++)
        {
            var labels = LabelsIn(lines[i]);
            if (labels.Count == 0) continue;

            var sameLine = datesByLine[i].Where(d => d.Pos > labels[0].Pos).ToList();
            if (sameLine.Count > 0)
            {
                // Each date belongs to the closest label before it.
                foreach (var d in sameLine)
                {
                    var label = labels.Where(l => l.Pos < d.Pos).OrderByDescending(l => l.Pos).First();
                    if (used.Add((i, d.Pos))) Assign(label.Kind, d.Date);
                }
                continue;
            }

            // Labels standing alone: a row like "Date of Issue   Date of Expiry", possibly split over several lines by OCR,
            // with the values on the lines that follow. Match them up in order.
            var group = labels.Select(l => l.Kind).ToList();
            int j = i + 1;
            while (j < lines.Count && j <= i + 3 && datesByLine[j].Count == 0 && LabelsIn(lines[j]) is { Count: > 0 } more)
            {
                group.AddRange(more.Select(l => l.Kind));
                j++;
            }
            var values = new List<(int Line, int Pos, DateOnly Date)>();
            for (int k = j; k < lines.Count && k <= j + 3 && values.Count < group.Count; k++)
            {
                if (datesByLine[k].Count == 0) { if (LabelsIn(lines[k]).Count > 0) break; continue; }
                if (LabelsIn(lines[k]).Count > 0 && datesByLine[k].All(d => d.Pos > LabelsIn(lines[k])[0].Pos)) break;
                values.AddRange(datesByLine[k].Where(d => !used.Contains((k, d.Pos))).Select(d => (k, d.Pos, d.Date)));
            }
            for (int k = 0; k < Math.Min(group.Count, values.Count); k++)
            {
                used.Add((values[k].Line, values[k].Pos));
                Assign(group[k], values[k].Date);
            }
            i = j - 1;
        }
        if (issue is { } a && expiry is { } b && b < a) (issue, expiry) = (expiry, issue);

        // Unlabelled dates: the latest is the expiry; a date up to 15 years before it is the issue date; older ones are birth dates.
        var free = allDates.Where(d => !used.Contains((d.Line, d.Pos))).Select(d => d.Date)
            .Where(d => d != birth && d != mrz?.BirthDate).Distinct().OrderByDescending(d => d).ToList();
        if (expiry is null && mrz?.ExpiryDate is null && free.Count > 0 && (free.Count > 1 || free[0] > today.AddYears(-12)))
        {
            expiry = free[0];
            free.RemoveAt(0);
        }
        var limit = (expiry ?? mrz?.ExpiryDate);
        if (issue is null && limit is { } lim)
            issue = free.Where(d => d < lim && d >= lim.AddYears(-15) && d <= today && d != lim).Cast<DateOnly?>().FirstOrDefault();

        // Document number.
        string? number = null;
        var cnic = CnicDashed().Match(all);
        if (type is null or DocumentType.NationalIdCard && cnic.Success)
        {
            number = $"{cnic.Groups[1].Value}-{cnic.Groups[2].Value}-{cnic.Groups[3].Value}";
            type ??= DocumentType.NationalIdCard;
            country ??= "Pakistan";
        }
        else if (type is null or DocumentType.NationalIdCard && country == "Pakistan" && CnicPlain().Match(all) is { Success: true } plain)
        {
            var v = plain.Groups[1].Value;
            number = $"{v[..5]}-{v.Substring(5, 7)}-{v[12]}";
            type ??= DocumentType.NationalIdCard;
        }
        else if (country == "Pakistan" && type == DocumentType.Passport && PakPassport().Match(upper) is { Success: true } pp)
            number = pp.Groups[1].Value;
        else if (country == "Germany")
        {
            number = GermanNumber().Matches(upper).Select(m => m.Groups[1].Value)
                .FirstOrDefault(v => v.Count(char.IsDigit) >= 2 && v.Count(char.IsLetter) >= 1);
        }
        number ??= LabelledValue(lines, ["passport no", "passport number", "document no", "document number", "card no", "pass-nr", "ausweisnummer", "dokumentennummer"],
            v => NumberToken().Match(v.ToUpperInvariant()) is { Success: true } m ? m.Value : null);

        // Name.
        string? name = null;
        var surname = LabelledValue(lines, ["name/surname", "surname", "nachname", "familienname"], NameValue);
        var given = LabelledValue(lines, ["given names", "given name", "vornamen", "vorname", "first name", "forenames", "prénoms"], NameValue);
        // German cards label the surname just "Name" next to "Vornamen".
        if (given is not null && surname is null) surname = LabelledValue(lines, ["name"], NameValue, exactStart: true);
        if (surname is not null || given is not null) name = $"{given} {surname}".Trim();
        else name = LabelledValue(lines, ["name"], NameValue, exactStart: true);

        var authority = LabelledValue(lines, ["issuing authority", "ausstellende behörde", "authority", "behörde", "behorde", "autorité", "issued by"], AuthorityValue);
        if (authority is null && upper.Contains("NADRA") && type == DocumentType.NationalIdCard) authority = "NADRA";

        return new ScannedFields
        {
            Type = type,
            Country = country,
            HolderName = name is null ? null : TitleCase(name),
            DocumentNumber = number,
            IssueDate = issue,
            ExpiryDate = expiry,
            BirthDate = birth,
            IssuingAuthority = authority
        };
    }

    [GeneratedRegex(@"[A-Z0-9][A-Z0-9\-]{4,}[A-Z0-9]")] private static partial Regex NumberToken();

    private static string? DetectCountry(string upper)
    {
        (string Key, string Country)[] keys =
        [
            ("PAKISTAN", "Pakistan"), ("DEUTSCHLAND", "Germany"), ("GERMANY", "Germany"), ("ALLEMAGNE", "Germany"),
            ("UNITED KINGDOM", "United Kingdom"), ("UNITED ARAB EMIRATES", "United Arab Emirates"), ("SAUDI ARABIA", "Saudi Arabia"),
            ("KINGDOM OF SAUDI", "Saudi Arabia")
        ];
        // The country named first is usually the heading of the card.
        return keys.Select(k => (k.Country, Pos: upper.IndexOf(k.Key, StringComparison.Ordinal)))
            .Where(k => k.Pos >= 0).OrderBy(k => k.Pos).Select(k => k.Country).FirstOrDefault();
    }

    private static DocumentType? DetectType(string upper)
    {
        if (upper.Contains("AUFENTHALTSTITEL") || upper.Contains("RESIDENCE PERMIT") || upper.Contains("AUFENTHALTSERLAUBNIS") || upper.Contains("NIEDERLASSUNGSERLAUBNIS") || upper.Contains("AUFENTHALTSKARTE") || upper.Contains("BLAUE KARTE")) return DocumentType.ResidencePermit;
        if (upper.Contains("FÜHRERSCHEIN") || upper.Contains("FUHRERSCHEIN") || upper.Contains("DRIVING LICEN") || upper.Contains("DRIVING PERMIT")) return DocumentType.DrivingLicence;
        if (upper.Contains("PERSONALAUSWEIS") || upper.Contains("IDENTITY CARD") || upper.Contains("NICOP") || upper.Contains("CNIC")) return DocumentType.NationalIdCard;
        if (upper.Contains("PASSPORT") || upper.Contains("REISEPASS") || upper.Contains("PASSEPORT")) return DocumentType.Passport;
        if (upper.Contains("VISUM") || Regex.IsMatch(upper, @"\bVISA\b")) return DocumentType.Visa;
        return null;
    }

    private static readonly string[] NotNames =
    [
        "FATHER", "HUSBAND", "MOTHER", "GENDER", "SEX", "COUNTRY", "STAY", "IDENTITY", "DATE", "BIRTH", "NATIONALITY", "SIGNATURE",
        "HOLDER", "PAKISTAN", "GERMANY", "DEUTSCHLAND", "PASSPORT", "CARD", "NUMBER", "GEBURT", "STAATS", "GIVEN", "SURNAME", "VORNAME",
        "NAME", "NOM", "PRÉNOMS", "PRENOMS", "TYPE", "CODE", "AUTHORITY", "REPUBLIC", "ISLAMIC", "BUNDESREPUBLIK"
    ];

    private static string? NameValue(string v)
    {
        v = v.Trim(' ', ':', '/', '.', ',', '-');
        if (v.Length < 2 || v.Length > 60) return null;
        if (!v.All(c => char.IsLetter(c) || c is ' ' or '-' or '\'' or '.')) return null;
        var upper = v.ToUpperInvariant();
        if (NotNames.Any(n => upper.Split(' ', '/').Contains(n))) return null;
        return v;
    }

    private static string? AuthorityValue(string v)
    {
        v = v.Trim(' ', ':', '/', '.', ',');
        if (v.Length < 2 || v.Length > 60 || v.Any(char.IsDigit)) return null;
        var upper = v.ToUpperInvariant();
        if (upper.Contains("DATE") || upper.Contains("DATUM")) return null;
        return v;
    }

    /// <summary>The value after a label on the same line, or on the next line when the label stands alone.</summary>
    private static string? LabelledValue(List<string> lines, string[] labels, Func<string, string?> accept, bool exactStart = false)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            var lower = lines[i].ToLowerInvariant();
            foreach (var label in labels)
            {
                var at = lower.IndexOf(label, StringComparison.Ordinal);
                if (at < 0) continue;
                if (exactStart && (at != 0 || (lower.Length > label.Length && char.IsLetter(lower[label.Length])))) continue;
                if (at > 0 && char.IsLetter(lower[at - 1])) continue;

                // Strip any translations of the label ("Name/Surname/Nom", "Vornamen / Given names").
                var rest = StripTranslations(lines[i][(at + label.Length)..]);
                if (rest.Length > 0 && accept(rest) is { } same) return same;
                for (int j = i + 1; j < Math.Min(lines.Count, i + 3); j++)
                {
                    if (accept(lines[j]) is { } next) return next;
                }
            }
        }
        return null;
    }

    /// <summary>Drops "/Surname/Nom"-style translations after a label, then a colon.</summary>
    private static string StripTranslations(string rest)
    {
        rest = rest.TrimStart();
        while (rest.StartsWith('/'))
        {
            var next = rest.IndexOfAny(['/', ':'], 1);
            rest = next < 0 ? "" : rest[next..].TrimStart();
            if (rest.StartsWith(':')) break;
        }
        return rest.TrimStart(':', ' ', '.');
    }

    private static DateOnly? SafeDate(int y, int m, int d) =>
        y is >= 1900 and <= 2100 && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : null;

    private static string TitleCase(string s)
    {
        s = Regex.Replace(s.Trim(), @"\s+", " ");
        return s.Any(char.IsLower) ? s : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());
    }
}
