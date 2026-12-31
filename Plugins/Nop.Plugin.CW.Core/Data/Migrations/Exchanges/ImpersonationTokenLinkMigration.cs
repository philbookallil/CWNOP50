using FluentMigrator;
using FluentMigrator.Builders.Create.Table;
using Nop.Data.Extensions;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Exchanges;

namespace Nop.Plugin.CW.Core.Data.Migrations;

/// <summary>
/// Creates CORE_EX_ImpersonationToken again on a database installed when it had other columns
/// </summary>
/// <remarks>
/// Nothing wrote to the table before these columns, so it is empty and is dropped rather than changed column by column.
/// An installation creates it from <see cref="SchemaMigration"/> and nop marks this migration as applied without running
/// it; a table that already has the new columns is left alone.
/// </remarks>
[NopMigration(MigrationVersions.ImpersonationTokenLink, "CW.Core CORE_EX_ImpersonationToken link columns", MigrationProcessType.Update)]
public class ImpersonationTokenLinkMigration : Migration
{
    public override void Up()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(ImpersonationToken));

        if (Schema.Table(table).Exists())
        {
            if (Schema.Table(table).Column(nameof(ImpersonationToken.TokenHash)).Exists())
                return;

            Delete.Table(table);
        }

        //not nop's CreateTableIfNotExists: it asks the database, where the table is still there until this migration has run
        ((CreateTableExpressionBuilder)Create.Table(table)).RetrieveTableExpressions(typeof(ImpersonationToken));
    }

    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(ImpersonationToken));

        if (Schema.Table(table).Exists())
            Delete.Table(table);
    }
}