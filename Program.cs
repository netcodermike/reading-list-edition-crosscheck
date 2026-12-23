using System.Text.Json;

try
{
    if (args.Length != 1)
        throw new ArgumentException("Pass one path to a JSON input file, such as sample.json.");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    CheckFields(data.RootElement);
    Console.WriteLine(JsonSerializer.Serialize(
        Analyze(data.RootElement),
        new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static void CheckFields(JsonElement node)
{
    if (node.ValueKind == JsonValueKind.Array)
    {
        foreach (var item in node.EnumerateArray()) CheckFields(item);
    }
    else if (node.ValueKind == JsonValueKind.Object)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in node.EnumerateObject())
        {
            if (!keys.Add(field.Name)) throw new ArgumentException($"Duplicate field: {field.Name}");
            CheckFields(field.Value);
        }
    }
}

static object Analyze(JsonElement input)
{
    Edition[] catalog = ReadRows(input, "catalog");
    Edition[] expected = ReadRows(input, "expected");
    var invalidCatalog = catalog.Where(row => row.Normalized is null)
        .Select(row => new { row.RowNumber, row.Isbn }).ToArray();
    var byIsbn = catalog.Where(row => row.Normalized is not null)
        .ToLookup(row => row.Normalized!, StringComparer.Ordinal);
    var rows = expected.Select(row =>
    {
        Edition[] candidates = row.Normalized is null ? [] : byIsbn[row.Normalized].ToArray();
        string status = row.Normalized is null ? "invalid-isbn"
            : candidates.Length == 0 ? "not-found"
            : candidates.All(candidate => Matches(row, candidate)) ? "match" : "edition-conflict";
        return new
        {
            row.RowNumber, row.Isbn, row.Normalized, row.Title, row.EditionLabel, Status = status,
            Candidates = candidates.Select(candidate => new
            {
                candidate.RowNumber, candidate.Title, candidate.EditionLabel,
                MatchesExpected = Matches(row, candidate)
            })
        };
    }).ToArray();

    return new
    {
        DuplicateCatalogIsbns = byIsbn.Where(group => group.Count() > 1).Select(group => group.Key).Order(StringComparer.Ordinal),
        ExpectedCount = expected.Length,
        Matched = rows.Count(row => row.Status == "match"),
        Conflicts = rows.Count(row => row.Status == "edition-conflict"),
        Missing = rows.Count(row => row.Status == "not-found"),
        InvalidExpected = rows.Count(row => row.Status == "invalid-isbn"),
        InvalidCatalog = invalidCatalog,
        Results = rows
    };
}

static Edition[] ReadRows(JsonElement input, string key) =>
    input.GetProperty(key).EnumerateArray().Select((item, index) =>
    {
        string isbn = RequiredText(item, "isbn");
        return new Edition(index + 1, isbn, NormalizeIsbn(isbn),
            RequiredText(item, "title").Trim(), RequiredText(item, "edition").Trim());
    }).ToArray();

static bool Matches(Edition expected, Edition candidate) =>
    StringComparer.OrdinalIgnoreCase.Equals(expected.Title, candidate.Title) &&
    StringComparer.OrdinalIgnoreCase.Equals(expected.EditionLabel, candidate.EditionLabel);

static string? NormalizeIsbn(string isbn)
{
    string digits = string.Concat(isbn.Where(character => character != '-' && !char.IsWhiteSpace(character)));
    if (digits.Length == 10 && digits.Take(9).All(char.IsAsciiDigit) &&
        (char.IsAsciiDigit(digits[9]) || digits[9] is 'X' or 'x'))
    {
        int last = digits[9] is 'X' or 'x' ? 10 : digits[9] - '0';
        if ((digits.Take(9).Select((digit, index) => (digit - '0') * (10 - index)).Sum() + last) % 11 != 0)
            return null;
        string prefix = "978" + digits[..9];
        return prefix + (char)('0' + Check13(prefix));
    }
    if (digits.Length != 13 || !digits.All(char.IsAsciiDigit) ||
        !(digits.StartsWith("978", StringComparison.Ordinal) || digits.StartsWith("979", StringComparison.Ordinal)))
        return null;
    return Check13(digits[..12]) == digits[12] - '0' ? digits : null;
}

static int Check13(string prefix)
{
    int sum = prefix.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3)).Sum();
    return (10 - sum % 10) % 10;
}

record Edition(int RowNumber, string Isbn, string? Normalized, string Title, string EditionLabel);
