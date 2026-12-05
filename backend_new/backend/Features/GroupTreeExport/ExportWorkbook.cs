using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using SpreadCheetah;
using SpreadCheetah.Styling;
using SpreadCheetah.Worksheets;

namespace Backend.Features.GroupTreeExport;

/// <summary>The export as an Excel workbook (SpreadCheetah).</summary>
public static class ExportWorkbook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string SheetName = "Medlemmer";
    public static readonly string[] Headers = ["Path", "Group name", "Member name", "Title"];
    private static readonly double[] ColumnWidths = [60, 30, 30, 25];

    /// <summary>
    /// Writes the workbook to a response body. SpreadCheetah writes part of it synchronously, which Kestrel refuses, so
    /// it's buffered (in memory, on disk past 32 KB) and then copied asynchronously.
    /// </summary>
    public static async Task WriteToResponseAsync(Stream body, IReadOnlyList<ExportRow> rows, CancellationToken ct)
    {
        await using var buffer = new FileBufferingWriteStream();
        await WriteAsync(buffer, rows, ct);
        await buffer.DrainBufferAsync(body, ct);
    }

    public static async Task WriteAsync(Stream stream, IReadOnlyList<ExportRow> rows, CancellationToken ct)
    {
        await using var spreadsheet = await Spreadsheet.CreateNewAsync(stream, cancellationToken: ct);

        var options = new WorksheetOptions
        {
            FrozenRows = 1,
            // Header plus rows, columns A to D
            AutoFilter = new AutoFilterOptions($"A1:D{rows.Count + 1}"),
        };
        for (var i = 0; i < ColumnWidths.Length; i++)
            options.Column(i + 1).Width = ColumnWidths[i];
        await spreadsheet.StartWorksheetAsync(SheetName, options, ct);

        var bold = spreadsheet.AddStyle(new Style { Font = { Bold = true } });
        await spreadsheet.AddRowAsync([.. Headers.Select(h => new StyledCell(h, bold))], ct);

        var cells = new DataCell[Headers.Length];
        foreach (var row in rows)
        {
            cells[0] = new DataCell(row.Path);
            cells[1] = new DataCell(row.GroupName);
            cells[2] = new DataCell(row.MemberName);
            cells[3] = new DataCell(row.Title);
            await spreadsheet.AddRowAsync(cells, ct);
        }

        await spreadsheet.FinishAsync(ct);
    }

    /// <summary>
    /// <c>&lt;group name&gt;.xlsx</c>, with characters Windows or macOS refuse in file names replaced by "_" (and no
    /// trailing dots or spaces, which Windows drops).
    /// </summary>
    public static string FileName(string groupName)
    {
        var name = new StringBuilder(groupName.Length);
        foreach (var c in groupName.Trim())
            name.Append(char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? '_' : c);
        var trimmed = name.ToString().TrimEnd('.', ' ');
        return $"{(trimmed.Length == 0 ? "export" : trimmed)}.xlsx";
    }
}
