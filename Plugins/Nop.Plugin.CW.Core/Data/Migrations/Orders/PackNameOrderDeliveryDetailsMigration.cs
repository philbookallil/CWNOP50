using FluentMigrator;
using Nop.Data.Mapping;
using Nop.Data.Migrations;
using Nop.Plugin.CW.Core.Domain.Orders;

namespace Nop.Plugin.CW.Core.Data.Migrations;

/// <summary>
/// Adds OrderShipping.DeliveryAddressSourceId and OrderShipping.SourceAddressId, and PackNameOrderItem.POEntry, to a
/// database installed before the columns were part of the schema
/// </summary>
/// <remarks>
/// An installation creates the columns from the entities and nop marks this migration as applied without running it;
/// a plugin update runs it, and it adds each column only when it is missing. Destination rows saved before it read
/// <see cref="DeliveryAddressSource.None"/> and lines saved before it have no PO number.
/// </remarks>
[NopMigration(MigrationVersions.PackNameOrderDeliveryDetails, "CW.Core packname order delivery address source and PO number", MigrationProcessType.Update)]
public class PackNameOrderDeliveryDetailsMigration : Migration
{
    public override void Up()
    {
        var orderShippingTable = NameCompatibilityManager.GetTableName(typeof(OrderShipping));

        if (!Schema.Table(orderShippingTable).Column(nameof(OrderShipping.DeliveryAddressSourceId)).Exists())
            Alter.Table(orderShippingTable).AddColumn(nameof(OrderShipping.DeliveryAddressSourceId))
                .AsInt32().NotNullable().WithDefaultValue((int)DeliveryAddressSource.None);

        if (!Schema.Table(orderShippingTable).Column(nameof(OrderShipping.SourceAddressId)).Exists())
            Alter.Table(orderShippingTable).AddColumn(nameof(OrderShipping.SourceAddressId)).AsInt32().Nullable();

        var packNameOrderItemTable = NameCompatibilityManager.GetTableName(typeof(PackNameOrderItem));

        if (!Schema.Table(packNameOrderItemTable).Column(nameof(PackNameOrderItem.POEntry)).Exists())
            Alter.Table(packNameOrderItemTable).AddColumn(nameof(PackNameOrderItem.POEntry)).AsString(255).Nullable();
    }

    public override void Down()
    {
        var packNameOrderItemTable = NameCompatibilityManager.GetTableName(typeof(PackNameOrderItem));

        if (Schema.Table(packNameOrderItemTable).Column(nameof(PackNameOrderItem.POEntry)).Exists())
            Delete.Column(nameof(PackNameOrderItem.POEntry)).FromTable(packNameOrderItemTable);

        var orderShippingTable = NameCompatibilityManager.GetTableName(typeof(OrderShipping));

        if (Schema.Table(orderShippingTable).Column(nameof(OrderShipping.SourceAddressId)).Exists())
            Delete.Column(nameof(OrderShipping.SourceAddressId)).FromTable(orderShippingTable);

        if (Schema.Table(orderShippingTable).Column(nameof(OrderShipping.DeliveryAddressSourceId)).Exists())
            Delete.Column(nameof(OrderShipping.DeliveryAddressSourceId)).FromTable(orderShippingTable);
    }
}
