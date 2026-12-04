using ClosedXML.Excel;

namespace Nop.Plugin.CW.Dashboard.Services.Reports;

/// <summary>
/// The kind of value a report column holds, which decides its Excel cell format.
/// </summary>
public enum DashboardExportColumnKind
{
    Text,

    /// <summary>
    /// A whole number (counts).
    /// </summary>
    Integer,

    /// <summary>
    /// An amount with two decimals, written as a number so Excel can add it up.
    /// </summary>
    Money,

    /// <summary>
    /// A date (local, no time).
    /// </summary>
    Date,

    /// <summary>
    /// A share, 0–100, written as a percentage with one decimal.
    /// </summary>
    Percent
}

/// <summary>
/// One column of an exported report.
/// </summary>
public record DashboardExportColumn(string Header, DashboardExportColumnKind Kind);

/// <summary>
/// Writes a report as an Excel workbook: its title lines (report, store, site, period), a header row, the rows, and a
/// notice when the rows were cut at the cap.
/// </summary>
public static class DashboardExcelWriter
{
    /// <summary>
    /// The workbook's bytes.
    /// </summary>
    /// <param name="sheetName">The sheet's name (cut to Excel's 31 characters)</param>
    /// <param name="titleLines">Lines above the table</param>
    /// <param name="columns">The columns</param>
    /// <param name="rows">One value per column per row; null leaves the cell empty</param>
    /// <param name="truncatedNotice">A line under the table when the rows were cut; null when they were not</param>
    public static byte[] Write(string sheetName, IList<string> titleLines, IList<DashboardExportColumn> columns,
        IEnumerable<object[]> rows, string truncatedNotice = null)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(string.IsNullOrWhiteSpace(sheetName)
            ? "Report"
            : new string(sheetName.Where(c => !"[]:*?/\\".Contains(c)).Take(31).ToArray()));

        var row = 1;
        foreach (var line in titleLines)
        {
            sheet.Cell(row, 1).Value = line;
            if (row == 1)
                sheet.Cell(row, 1).Style.Font.Bold = true;
            row++;
        }
        row++;

        var headerRow = row;
        for (var c = 0; c < columns.Count; c++)
        {
            var cell = sheet.Cell(row, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E9EEF6");
        }
        row++;

        foreach (var values in rows)
        {
            for (var c = 0; c < columns.Count && c < values.Length; c++)
                SetCell(sheet.Cell(row, c + 1), values[c], columns[c].Kind);
            row++;
        }

        if (!string.IsNullOrEmpty(truncatedNotice))
        {
            sheet.Cell(row + 1, 1).Value = truncatedNotice;
            sheet.Cell(row + 1, 1).Style.Font.Italic = true;
        }

        sheet.SheetView.FreezeRows(headerRow);
        sheet.Columns(1, columns.Count).AdjustToContents(headerRow, Math.Max(headerRow, row - 1));

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    private static void SetCell(IXLCell cell, object value, DashboardExportColumnKind kind)
    {
        switch (value)
        {
            case null:
                return;
            case DateTime date when kind == DashboardExportColumnKind.Date:
                cell.Value = date.Date;
                cell.Style.DateFormat.Format = "yyyy-mm-dd";
                return;
            case decimal or int or long or double:
                var number = Convert.ToDecimal(value);
                if (kind == DashboardExportColumnKind.Percent)
                {
                    cell.Value = number / 100m;
                    cell.Style.NumberFormat.Format = "0.0%";
                }
                else
                {
                    cell.Value = number;
                    cell.Style.NumberFormat.Format = kind == DashboardExportColumnKind.Money ? "#,##0.00" : "0";
                }
                return;
            default:
                cell.Value = value.ToString();
                return;
        }
    }
}
