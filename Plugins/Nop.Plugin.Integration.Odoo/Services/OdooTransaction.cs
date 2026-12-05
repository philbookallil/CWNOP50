using System.Transactions;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// The transaction a delivery is recorded in.
/// </summary>
/// <remarks>
/// Read committed, not the Serializable a bare <see cref="TransactionScope"/> defaults to, which would keep range locks
/// on every row nop's shipment code reads. Work inside a scope must run one call at a time: two connections open at
/// once turn it into a distributed transaction, which fails.
/// </remarks>
public static class OdooTransaction
{
    /// <summary>
    /// How long a scope may stay open: under nop's 100-second limit on a scheduled task's request.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Opens a read-committed scope that flows across awaits.
    /// </summary>
    /// <returns>The scope; call Complete on it to commit</returns>
    public static TransactionScope Begin() =>
        new(TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted, Timeout = Timeout },
            TransactionScopeAsyncFlowOption.Enabled);
}
