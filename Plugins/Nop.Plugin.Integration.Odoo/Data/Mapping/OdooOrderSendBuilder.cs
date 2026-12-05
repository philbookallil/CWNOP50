using FluentMigrator.Builders.Create.Table;
using Nop.Data.Mapping.Builders;
using Nop.Plugin.Integration.Odoo.Domain;

namespace Nop.Plugin.Integration.Odoo.Data.Mapping;

public class OdooOrderSendBuilder : NopEntityBuilder<OdooOrderSend>
{
    public override void MapEntity(CreateTableExpressionBuilder table)
    {
        table
            .WithColumn(nameof(OdooOrderSend.NopOrderId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.StoreId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.StateId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.Message)).AsString(int.MaxValue).Nullable()
            .WithColumn(nameof(OdooOrderSend.Attempts)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.LastAttemptOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.NextAttemptOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.SentOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.StatusJson)).AsString(int.MaxValue).Nullable()
            .WithColumn(nameof(OdooOrderSend.StatusReadOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.NextStatusReadOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.ProgressId)).AsInt32().NotNullable()
            .WithColumn(nameof(OdooOrderSend.OdooOrderNames)).AsString(400).Nullable()
            .WithColumn(nameof(OdooOrderSend.DoneOnUtc)).AsDateTime2().Nullable()
            .WithColumn(nameof(OdooOrderSend.OdooStoreId)).AsInt32().Nullable()
            .WithColumn(nameof(OdooOrderSend.StatusTriedOnUtc)).AsDateTime2().Nullable();
    }
}
