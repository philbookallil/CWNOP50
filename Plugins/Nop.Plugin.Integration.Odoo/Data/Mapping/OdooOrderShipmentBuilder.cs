using FluentMigrator.Builders.Create.Table;
using Nop.Data.Mapping.Builders;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Mapping;

public class OdooOrderShipmentBuilder : NopEntityBuilder<OdooOrderShipment>
{
    public override void MapEntity(CreateTableExpressionBuilder table)
    {
        table
            .WithColumn(nameof(OdooOrderShipment.NopOrderId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderShipment.DeliveryReference)).AsString(64).NotNullable()
            .WithColumn(nameof(OdooOrderShipment.SaleOrder)).AsString(64).Nullable()
            .WithColumn(nameof(OdooOrderShipment.ShipmentId)).AsInt32().Nullable()
            .WithColumn(nameof(OdooOrderShipment.Note)).AsString(OdooOrderShipment.NoteMaxLength).Nullable()
            .WithColumn(nameof(OdooOrderShipment.CreatedOnUtc)).AsDateTime2().NotNullable()
            .WithColumn(nameof(OdooOrderShipment.DeliverFailedOnUtc)).AsDateTime2().Nullable();
    }
}
