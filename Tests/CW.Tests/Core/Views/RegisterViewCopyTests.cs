using AwesomeAssertions;
using NUnit.Framework;

namespace CW.Tests.Core.Views;

/// <summary>
/// CW.Core's copy of nop's registration page is nop's page plus the call that draws CW's fields. This fails when a nop
/// upgrade changes the page, which means the copy has to be made again
/// </summary>
[TestFixture]
public class RegisterViewCopyTests
{
    private const string INVOKE = "@await Component.InvokeAsync(typeof(SelfRegistrationViewComponent))";

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NopCommerce.sln")))
            directory = directory.Parent;

        directory.Should().NotBeNull("the tests run inside the repository");
        return directory!.FullName;
    }

    private static List<string> Nops() =>
        File.ReadAllLines(Path.Combine(RepositoryRoot(), "Presentation", "Nop.Web", "Views", "Customer", "Register.cshtml")).ToList();

    private static List<string> Copy() =>
        File.ReadAllLines(Path.Combine(RepositoryRoot(), "Plugins", "Nop.Plugin.CW.Core", "Views", "Customer", "Register.cshtml")).ToList();

    [Test]
    public void The_copy_is_nops_page_with_CWs_lines_added()
    {
        var copy = Copy();

        copy[0].Should().StartWith("@*", "the first line says where the copy comes from");
        copy.RemoveAt(0);

        var invoke = copy.FindIndex(line => line.Trim() == INVOKE);
        invoke.Should().BePositive();
        copy[invoke - 1].Trim().Should().StartWith("@* CW.Core:");
        copy.RemoveRange(invoke - 1, 2);

        copy.Should().Equal(Nops());
    }

    [Test]
    public void CWs_fields_are_inside_nops_form()
    {
        var copy = Copy();
        var invoke = copy.FindIndex(line => line.Trim() == INVOKE);

        copy.FindIndex(line => line.Contains("<form ")).Should().BeInRange(0, invoke);
        copy.FindIndex(line => line.Contains("</form>")).Should().BeGreaterThan(invoke);
    }
}
