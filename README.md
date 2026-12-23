# Reading List Edition Crosscheck

Match a list of expected editions to catalog entries using normalized ISBNs and flag conflicts and check-digit errors.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

List expected reading-list records and locally cataloged records with an ISBN, title, and edition label. The examples use invented titles. Spaces and hyphens inside identifiers are ignored. A valid ISBN-10 is converted to the equivalent 978-prefixed ISBN-13.

Title and edition comparisons ignore letter case and surrounding whitespace. A canonical identifier with any disagreeing catalog record shows an edition conflict. Invalid catalog identifiers appear in their own list. Row numbers are one-based within their input array.

## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.

## Report field `duplicateCatalogIsbns`

Sorted ISBN-13 identifiers appearing more than once after converting valid ISBN-10 entries.

Every JSON object must have unique field names, including nested records.
