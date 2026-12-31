using System.Reflection;
using AwesomeAssertions;
using FluentMigrator;
using FluentMigrator.Expressions;
using FluentMigrator.Infrastructure;
using Moq;
using Nop.Core.Infrastructure;
using Nop.Data.Mapping;
using Nop.Data.Mapping.Builders;
using Nop.Plugin.CW.Core.Data.Mapping;
using Nop.Plugin.CW.Core.Data.Mapping.Exchanges;
using Nop.Plugin.CW.Core.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using NUnit.Framework;

namespace CW.Tests.Core.Data;

/// <summary>
/// The update replaces the old link table by the new one, and leaves a new one alone
/// </summary>
[TestFixture]
public class ImpersonationTokenLinkMigrationTests
{
    private const string Table = "CORE_EX_ImpersonationToken";

    private ITypeFinder _typeFinder = null!;
    private IEngine _engine = null!;

    /// <summary>
    /// Forgets the names NameCompatibilityManager loaded, so a later test loads its own
    /// </summary>
    private static void ResetNameCompatibility()
    {
        var type = typeof(NameCompatibilityManager);
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;

        ((Dictionary<Type, string>)type.GetField("_tableNames", flags)!.GetValue(null)!).Clear();
        ((Dictionary<(Type, string), string>)type.GetField("_columnName", flags)!.GetValue(null)!).Clear();
        ((IList<Type>)type.GetField("_loadedFor", flags)!.GetValue(null)!).Clear();
        type.GetField("_isInitialized", flags)!.SetValue(null, false);
    }

    [OneTimeSetUp]
    public void SetUpEngine()
    {
        var typeFinder = new Mock<ITypeFinder>();
        typeFinder.Setup(finder => finder.FindClassesOfType<INameCompatibility>(It.IsAny<bool>())).Returns([typeof(CWNameCompatibility)]);
        typeFinder.Setup(finder => finder.FindClassesOfType(typeof(IEntityBuilder), It.IsAny<bool>())).Returns([typeof(ImpersonationTokenBuilder)]);
        _typeFinder = Singleton<ITypeFinder>.Instance;
        Singleton<ITypeFinder>.Instance = typeFinder.Object;
        ResetNameCompatibility();

        var engine = new Mock<IEngine>();
        engine.Setup(value => value.ResolveUnregistered(It.IsAny<Type>())).Returns((Type type) => Activator.CreateInstance(type)!);
        _engine = EngineContext.Current;
        EngineContext.Replace(engine.Object);
    }

    [OneTimeTearDown]
    public void RestoreEngine()
    {
        Singleton<ITypeFinder>.Instance = _typeFinder;
        EngineContext.Replace(_engine);
        ResetNameCompatibility();
    }

    /// <summary>
    /// What the update asks the database to do, in order
    /// </summary>
    private static List<IMigrationExpression> Update(bool tableExists, bool isNew)
    {
        //the answers are the database's before the migration runs, as in nop
        var schema = new Mock<IQuerySchema>();
        schema.Setup(query => query.TableExists(It.IsAny<string>(), Table)).Returns(tableExists);
        schema.Setup(query => query.ColumnExists(It.IsAny<string>(), Table, nameof(ImpersonationToken.TokenHash))).Returns(isNew);

        var expressions = new List<IMigrationExpression>();
        var context = new Mock<IMigrationContext>();
        context.SetupGet(value => value.Expressions).Returns(expressions);
        context.SetupGet(value => value.QuerySchema).Returns(schema.Object);

        new ImpersonationTokenLinkMigration().GetUpExpressions(context.Object);

        return expressions;
    }

    [Test]
    public void The_old_table_is_dropped_and_created_again()
    {
        var expressions = Update(tableExists: true, isNew: false);

        expressions.Should().HaveCount(2);
        expressions[0].Should().BeOfType<DeleteTableExpression>().Which.TableName.Should().Be(Table);

        var created = expressions[1].Should().BeOfType<CreateTableExpression>().Subject;
        created.TableName.Should().Be(Table);
        created.Columns.Select(column => column.Name).Should().BeEquivalentTo(
            typeof(ImpersonationToken).GetProperties().Select(property => property.Name));
    }

    [Test]
    public void A_missing_table_is_created()
        => Update(tableExists: false, isNew: false).Should().ContainSingle().Which.Should().BeOfType<CreateTableExpression>();

    [Test]
    public void A_new_table_is_left_alone()
        => Update(tableExists: true, isNew: true).Should().BeEmpty();
}
