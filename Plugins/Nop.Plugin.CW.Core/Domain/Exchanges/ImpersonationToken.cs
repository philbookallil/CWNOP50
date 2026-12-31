using Nop.Core;

namespace Nop.Plugin.CW.Core.Domain.Exchanges;

/// <summary>
/// The link that lets a member of staff act as a customer on that customer's own store, and the session it opened
/// </summary>
/// <remarks>
/// A member of staff has one at a time: creating a link deletes their earlier ones, and finishing the session deletes
/// the record, so the table needs no clean-up.
/// </remarks>
public class ImpersonationToken : BaseEntity
{
    /// <summary>
    /// Gets or sets the SHA-256 hash of the link's token; the token itself is never stored
    /// </summary>
    public string TokenHash { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the member of staff who asked for the link
    /// </summary>
    public int OwnerId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the customer they act as
    /// </summary>
    public int CustomerId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the store the link opens
    /// </summary>
    public int StoreId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the store the link was asked for on
    /// </summary>
    public int OriginStoreId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the return request the member of staff goes back to
    /// </summary>
    public int ReturnRequestId { get; set; }

    /// <summary>
    /// Gets or sets the date and time the link was created
    /// </summary>
    public DateTime CreatedOnUtc { get; set; }

    /// <summary>
    /// Gets or sets the date and time the link was used; null while it can still be used
    /// </summary>
    public DateTime? UsedOnUtc { get; set; }
}