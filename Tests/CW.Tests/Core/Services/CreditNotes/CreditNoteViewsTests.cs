using AwesomeAssertions;
using NUnit.Framework;

namespace CW.Tests.Core.Services.CreditNotes;

/// <summary>
/// The store credit views leave out the orders that gave their credit back: the cancelled and the deleted ones.
/// Reads the source, because the class that holds the scripts needs a running nop to load.
/// </summary>
[TestFixture]
public class CreditNoteViewsTests
{
    private static string Script(string field)
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NopCommerce.sln")))
            directory = directory.Parent;

        directory.Should().NotBeNull("the tests run inside the repository");

        var source = File.ReadAllText(Path.Combine(directory!.FullName, "Plugins", "Nop.Plugin.CW.Core", "Services", "DataBase", "CWDatabaseService.cs"));
        var start = source.IndexOf($"static readonly string {field} =", StringComparison.Ordinal);
        start.Should().BePositive();

        return source[start..source.IndexOf("\";", start, StringComparison.Ordinal)];
    }

    [TestCase("CreateViewCreditNoteRemainSql")]
    [TestCase("CreateViewCreditNoteHistoryRemainSql")]
    public void What_a_cancelled_or_deleted_order_spent_is_not_counted(string field)
    {
        Script(field).Should().Contain("CASE WHEN o.OrderStatusId != 40 AND o.[Deleted] = 0 THEN h.[Amount] ELSE 0 END");
    }

    [Test]
    public void The_note_of_a_return_ends_with_its_order_and_a_manual_one_does_not()
    {
        var script = Script("CreateViewCreditNoteRemainSql");

        script.Should().Contain("CASE WHEN cn.[ReturnRequestId] > 0 AND (src.[OrderStatusId] = 40 OR src.[Deleted] = 1) THEN 0");
        script[script.IndexOf("GROUP BY", StringComparison.Ordinal)..].Should().Contain("src.[OrderStatusId], src.[Deleted]");
    }
}
