using FluentMigrator;
using Nop.Data.Extensions;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Migrations;

/// <summary>
/// Adds <c>Odoo_OrderSend</c>, one row per nop order sent to Odoo through the addon's import, and drops
/// <c>Odoo_OrderMapping</c>, the record of the sale orders the earlier send made one by one. Runs on install and on
/// update (<see cref="MigrationProcessType.NoMatter"/>) and creates nothing that already exists.
/// </summary>
[NopMigration(MigrationVersions.OrderSend, "Integration.Odoo order send", MigrationProcessType.NoMatter)]
public class OrderSendMigration : Migration
{
    /// <summary>
    /// The table of the earlier send, named here because its entity is gone.
    /// </summary>
    private const string OrderMappingTable = "Odoo_OrderMapping";

    /// <summary>
    /// Apply schema changes.
    /// </summary>
    public override void Up()
    {
        if (Schema.Table(OrderMappingTable).Exists())
            Delete.Table(OrderMappingTable);

        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (Schema.Table(table).Exists())
            return;

        this.CreateTableIfNotExists<OdooOrderSend>();

        // One row per order: a send updates it, never adds a second
        Create.Index($"IX_{table}_{nameof(OdooOrderSend.NopOrderId)}")
            .OnTable(table)
            .OnColumn(nameof(OdooOrderSend.NopOrderId)).Ascending()
            .WithOptions().Unique();

        // The scheduled task looks for the statuses that are due
        Create.Index($"IX_{table}_{nameof(OdooOrderSend.NextStatusReadOnUtc)}")
            .OnTable(table)
            .OnColumn(nameof(OdooOrderSend.NextStatusReadOnUtc)).Ascending();
    }

    /// <summary>
    /// Revert schema changes.
    /// </summary>
    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (Schema.Table(table).Exists())
            Delete.Table(table);
    }
}
