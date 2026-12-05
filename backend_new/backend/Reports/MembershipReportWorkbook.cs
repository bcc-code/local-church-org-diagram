using Backend.Excel;
using SpreadCheetah;

namespace Backend.Reports;

/// <summary>The membership report as an Excel workbook (SpreadCheetah): one row per person.</summary>
public static class MembershipReportWorkbook
{
    public const string SheetName = "Memberships";

    /// <summary>Separates a person's groups in the Groups cell.</summary>
    public const string GroupSeparator = "; ";

    private static readonly (string Header, double Width)[] Columns =
        [("Person UID", 38), ("Name", 30), ("Groups", 100), ("Group count", 13)];

    public static async Task WriteAsync(Stream stream, IReadOnlyList<MembershipReportRow> rows, CancellationToken ct)
    {
        await using var spreadsheet = await Spreadsheet.CreateNewAsync(stream, cancellationToken: ct);
        await ExcelTable.StartAsync(spreadsheet, SheetName, Columns, rows.Count, ct);

        var cells = new DataCell[Columns.Length];
        foreach (var row in rows)
        {
            cells[0] = new DataCell(row.PersonUid.ToString());
            cells[1] = new DataCell(row.Name);
            cells[2] = new DataCell(string.Join(GroupSeparator, row.Groups));
            cells[3] = new DataCell(row.GroupCount);
            await spreadsheet.AddRowAsync(cells, ct);
        }

        await spreadsheet.FinishAsync(ct);
    }
}
