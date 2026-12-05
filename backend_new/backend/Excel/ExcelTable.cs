using SpreadCheetah;
using SpreadCheetah.Styling;
using SpreadCheetah.Worksheets;

namespace Backend.Excel;

/// <summary>A worksheet laid out as a table (SpreadCheetah): bold header row, frozen, with an auto filter.</summary>
public static class ExcelTable
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>
    /// Starts a worksheet with these columns (at most 26, A to Z) and writes its header row. The auto filter covers the
    /// header and <paramref name="rowCount"/> rows, so pass the number of rows written after it.
    /// </summary>
    public static async Task StartAsync(
        Spreadsheet spreadsheet, string sheetName, IReadOnlyList<(string Header, double Width)> columns, int rowCount,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns.Count, 26);

        var lastColumn = (char)('A' + columns.Count - 1);
        var options = new WorksheetOptions
        {
            FrozenRows = 1,
            AutoFilter = new AutoFilterOptions($"A1:{lastColumn}{rowCount + 1}"),
        };
        for (var i = 0; i < columns.Count; i++)
            options.Column(i + 1).Width = columns[i].Width;
        await spreadsheet.StartWorksheetAsync(sheetName, options, ct);

        var bold = spreadsheet.AddStyle(new Style { Font = { Bold = true } });
        await spreadsheet.AddRowAsync([.. columns.Select(c => new StyledCell(c.Header, bold))], ct);
    }
}
