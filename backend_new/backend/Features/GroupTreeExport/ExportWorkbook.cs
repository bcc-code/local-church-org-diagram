using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Backend.Excel;
using SpreadCheetah;

namespace Backend.Features.GroupTreeExport;

/// <summary>The export as an Excel workbook (SpreadCheetah).</summary>
public static class ExportWorkbook
{
    public const string ContentType = ExcelTable.ContentType;
    public const string SheetName = "Medlemmer";

    private static readonly (string Header, double Width)[] Columns =
        [("Path", 60), ("Group name", 30), ("Member name", 30), ("Title", 25)];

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

        await ExcelTable.StartAsync(spreadsheet, SheetName, Columns, rows.Count, ct);

        var cells = new DataCell[Columns.Length];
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
