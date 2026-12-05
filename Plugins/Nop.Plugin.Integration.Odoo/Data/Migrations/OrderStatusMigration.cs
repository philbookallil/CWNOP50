using FluentMigrator;
using Nop.Data.Extensions;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Migrations;

/// <summary>
/// Adds <c>Odoo_OrderShipment</c> (one row per Odoo delivery seen done) and <c>Odoo_OrderSend.OdooStoreId</c> /
/// <c>StatusTriedOnUtc</c>, then re-arms every status read that stopped. Runs on install and on update
/// (<see cref="MigrationProcessType.NoMatter"/>) and creates nothing that already exists.
/// </summary>
[NopMigration(MigrationVersions.OrderStatus, "Integration.Odoo order status and shipments", MigrationProcessType.NoMatter)]
public class OrderStatusMigration : Migration
{
    /// <summary>
    /// Apply schema changes.
    /// </summary>
    public override void Up()
    {
        var sendTable = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (Schema.Table(sendTable).Exists())
        {
            if (!Schema.Table(sendTable).Column(nameof(OdooOrderSend.OdooStoreId)).Exists())
                Alter.Table(sendTable).AddColumn(nameof(OdooOrderSend.OdooStoreId)).AsInt32().Nullable();

            if (!Schema.Table(sendTable).Column(nameof(OdooOrderSend.StatusTriedOnUtc)).Exists())
                Alter.Table(sendTable).AddColumn(nameof(OdooOrderSend.StatusTriedOnUtc)).AsDateTime2().Nullable();

            // A read stopped for good when its store lost the mapping, and those orders' deliveries were never seen.
            // Every sent row with no next read is read once more; NextStatusRead stops an order done long ago again.
            Execute.Sql($"UPDATE [{sendTable}] SET [{nameof(OdooOrderSend.NextStatusReadOnUtc)}] = SYSUTCDATETIME() "
                + $"WHERE [{nameof(OdooOrderSend.StateId)}] = {(int)OdooOrderSendState.Sent} AND [{nameof(OdooOrderSend.NextStatusReadOnUtc)}] IS NULL");
        }

        var shipmentTable = NameCompatibilityManager.GetTableName(typeof(OdooOrderShipment));
        this.CreateTableIfNotExists<OdooOrderShipment>();

        // A delivery is recorded once: a second recorder waits on this index and fails. Checked on its own, so a table
        // that exists without it still gets it
        var indexName = $"IX_{shipmentTable}_{nameof(OdooOrderShipment.NopOrderId)}_{nameof(OdooOrderShipment.DeliveryReference)}";
        if (Schema.Table(shipmentTable).Index(indexName).Exists())
            return;

        Create.Index(indexName)
            .OnTable(shipmentTable)
            .OnColumn(nameof(OdooOrderShipment.NopOrderId)).Ascending()
            .OnColumn(nameof(OdooOrderShipment.DeliveryReference)).Ascending()
            .WithOptions().Unique();
    }

    /// <summary>
    /// Revert schema changes.
    /// </summary>
    public override void Down()
    {
        var shipmentTable = NameCompatibilityManager.GetTableName(typeof(OdooOrderShipment));
        if (Schema.Table(shipmentTable).Exists())
            Delete.Table(shipmentTable);

        var sendTable = NameCompatibilityManager.GetTableName(typeof(OdooOrderSend));
        if (!Schema.Table(sendTable).Exists())
            return;

        if (Schema.Table(sendTable).Column(nameof(OdooOrderSend.OdooStoreId)).Exists())
            Delete.Column(nameof(OdooOrderSend.OdooStoreId)).FromTable(sendTable);

        if (Schema.Table(sendTable).Column(nameof(OdooOrderSend.StatusTriedOnUtc)).Exists())
            Delete.Column(nameof(OdooOrderSend.StatusTriedOnUtc)).FromTable(sendTable);
    }
}
