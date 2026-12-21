using FluentMigrator;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Migrations;

/// <summary>
/// Adds <c>Odoo_OrderShipment.DeliverFailedOnUtc</c> and an index on <c>ShipmentId</c>, which the scheduled step that
/// marks recorded shipments delivered and the shipment e-mail token look rows up by. Runs on install and on update
/// (<see cref="MigrationProcessType.NoMatter"/>) and creates nothing that already exists.
/// </summary>
[NopMigration(MigrationVersions.DeliveredStep, "Integration.Odoo shipments delivered later", MigrationProcessType.NoMatter)]
public class DeliveredStepMigration : Migration
{
    /// <summary>
    /// The index on the shipment column.
    /// </summary>
    protected static string IndexName(string table) => $"IX_{table}_{nameof(OdooOrderShipment.ShipmentId)}";

    /// <summary>
    /// Apply schema changes.
    /// </summary>
    public override void Up()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderShipment));
        if (!Schema.Table(table).Exists())
            return;

        if (!Schema.Table(table).Column(nameof(OdooOrderShipment.DeliverFailedOnUtc)).Exists())
            Alter.Table(table).AddColumn(nameof(OdooOrderShipment.DeliverFailedOnUtc)).AsDateTime2().Nullable();

        if (!Schema.Table(table).Index(IndexName(table)).Exists())
            Create.Index(IndexName(table))
                .OnTable(table)
                .OnColumn(nameof(OdooOrderShipment.ShipmentId)).Ascending()
                .WithOptions().NonClustered();
    }

    /// <summary>
    /// Revert schema changes.
    /// </summary>
    public override void Down()
    {
        var table = NameCompatibilityManager.GetTableName(typeof(OdooOrderShipment));
        if (!Schema.Table(table).Exists())
            return;

        if (Schema.Table(table).Index(IndexName(table)).Exists())
            Delete.Index(IndexName(table)).OnTable(table);

        if (Schema.Table(table).Column(nameof(OdooOrderShipment.DeliverFailedOnUtc)).Exists())
            Delete.Column(nameof(OdooOrderShipment.DeliverFailedOnUtc)).FromTable(table);
    }
}
