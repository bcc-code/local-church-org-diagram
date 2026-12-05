using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Backend.Tests;

/// <summary>Reads workbooks the app writes (SpreadCheetah), with the Open XML SDK.</summary>
public static class Xlsx
{
    /// <summary>
    /// The first sheet's name and its rows as text, each as wide as the header row, blank cells as "". Numbers come
    /// back as written, e.g. "2".
    /// </summary>
    public static (string Name, List<string[]> Rows) ReadFirstSheet(byte[] xlsx)
    {
        using var document = SpreadsheetDocument.Open(new MemoryStream(xlsx), isEditable: false);
        var workbook = document.WorkbookPart!;
        var sheet = workbook.Workbook!.Descendants<Sheet>().First();
        var part = (WorksheetPart)workbook.GetPartById(sheet.Id!);
        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(s => s.InnerText).ToList();

        var xmlRows = part.Worksheet!.Descendants<Row>().ToList();
        var width = xmlRows.FirstOrDefault()?.Elements<Cell>().Count() ?? 0;
        var rows = xmlRows.Select(row =>
        {
            var cells = new string[width];
            Array.Fill(cells, "");
            foreach (var (cell, index) in row.Elements<Cell>().Select((c, i) => (c, i)))
            {
                // SpreadCheetah may leave out cell references
                var column = cell.CellReference?.Value is { } reference ? reference[0] - 'A' : index;
                cells[column] = cell.DataType?.Value == CellValues.SharedString
                    ? shared![int.Parse(cell.InnerText)]
                    : cell.InnerText;
            }

            return cells;
        }).ToList();
        return (sheet.Name!, rows);
    }
}
