using AwesomeAssertions;
using ClosedXML.Excel;
using Nop.Plugin.CW.Dashboard.Services.Reports;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// An exported report opens in Excel with its title lines, a header row, the rows typed by their column (amounts as
/// numbers, dates as dates) and, when cut at the cap, a notice under the table.
/// </summary>
[TestFixture]
public class DashboardExcelWriterTests
{
    #region Utilities

    private static readonly DashboardExportColumn[] _columns =
    [
        new("Order #", DashboardExportColumnKind.Text),
        new("Placed on", DashboardExportColumnKind.Date),
        new("Lines", DashboardExportColumnKind.Integer),
        new("Spend", DashboardExportColumnKind.Money),
        new("Share", DashboardExportColumnKind.Percent)
    ];

    private static IXLWorksheet Open(byte[] content)
    {
        var workbook = new XLWorkbook(new MemoryStream(content));
        return workbook.Worksheets.First();
    }

    #endregion

    [Test]
    public void Title_lines_come_first_then_the_header_row()
    {
        var sheet = Open(DashboardExcelWriter.Write("Orders", ["Orders", "Store: Acme"], _columns, []));

        sheet.Name.Should().Be("Orders");
        sheet.Cell(1, 1).GetString().Should().Be("Orders");
        sheet.Cell(1, 1).Style.Font.Bold.Should().BeTrue();
        sheet.Cell(2, 1).GetString().Should().Be("Store: Acme");
        sheet.Cell(4, 1).GetString().Should().Be("Order #");
        sheet.Cell(4, 5).GetString().Should().Be("Share");
    }

    [Test]
    public void Values_are_written_by_their_column_kind()
    {
        var sheet = Open(DashboardExcelWriter.Write("Orders", ["Orders"], _columns,
            [["DEMO-001", new DateTime(2026, 11, 30, 14, 5, 0), 3, 157.28m, 64]]));

        var row = 4;
        sheet.Cell(row, 1).GetString().Should().Be("DEMO-001");
        sheet.Cell(row, 2).GetDateTime().Should().Be(new DateTime(2026, 11, 30));
        sheet.Cell(row, 3).GetDouble().Should().Be(3);
        sheet.Cell(row, 4).GetDouble().Should().Be(157.28);
        sheet.Cell(row, 4).Style.NumberFormat.Format.Should().Be("#,##0.00");
        sheet.Cell(row, 5).GetDouble().Should().Be(0.64);
        sheet.Cell(row, 5).Style.NumberFormat.Format.Should().Be("0.0%");
    }

    [Test]
    public void A_null_value_leaves_its_cell_empty()
    {
        var sheet = Open(DashboardExcelWriter.Write("Orders", ["Orders"], _columns, [["DEMO-002", null!, 1, 10m, 5]]));

        sheet.Cell(4, 2).IsEmpty().Should().BeTrue();
    }

    [Test]
    public void A_cut_report_says_so_under_the_table()
    {
        var sheet = Open(DashboardExcelWriter.Write("Orders", ["Orders"], _columns,
            [["DEMO-001", null!, 1, 1m, 1]], "Only the first 1 rows were exported."));

        // Title (1), blank (2), header (3), row (4), blank (5), notice (6)
        sheet.Cell(6, 1).GetString().Should().Be("Only the first 1 rows were exported.");
    }

    [TestCase("Spend [by] site?", "Spend by site")]
    [TestCase("", "Report")]
    public void The_sheet_name_is_made_valid(string given, string expected)
    {
        Open(DashboardExcelWriter.Write(given, [], _columns, [])).Name.Should().Be(expected);
    }
}
