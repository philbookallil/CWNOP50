using Nop.Core.Domain.Messages;
using Nop.Core.Domain.Shipping;
using Nop.Data;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Services.Events;
using Nop.Services.Logging;
using Nop.Services.Messages;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Adds <c>%Shipment.TrackingLinks%</c> to nop's shipment tokens: the con notes (or Odoo's tracking reference) of the
/// Odoo delivery a shipment was recorded from, each a link to the courier's tracking page when there is one, as the
/// order pages show them. A shipment that is not Odoo's, or whose delivery is not in the order's kept status, gives
/// its tracking number as text. The token is HTML: an admin puts it in a template's body, never its subject.
/// </summary>
public class OdooShipmentTokenConsumer : IConsumer<EntityTokensAddedEvent<Shipment>>, IConsumer<AdditionalTokensAddedEvent>
{
    #region Fields

    /// <summary>The token's key, without the percent signs.</summary>
    public const string TokenKey = "Shipment.TrackingLinks";

    protected readonly ILogger _logger;
    protected readonly IRepository<OdooOrderSend> _sendRepository;
    protected readonly IRepository<OdooOrderShipment> _recordRepository;
    protected readonly OdooSettings _settings;

    #endregion

    #region Ctor

    public OdooShipmentTokenConsumer(ILogger logger,
        IRepository<OdooOrderSend> sendRepository,
        IRepository<OdooOrderShipment> recordRepository,
        OdooSettings settings)
    {
        _logger = logger;
        _sendRepository = sendRepository;
        _recordRepository = recordRepository;
        _settings = settings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The tracking numbers of a shipment, with their links when it was recorded from an Odoo delivery the order's
    /// kept status still lists.
    /// </summary>
    protected async Task<IList<OdooTrackingLink>> GetLinksAsync(Shipment shipment)
    {
        var asText = string.IsNullOrWhiteSpace(shipment.TrackingNumber)
            ? new List<OdooTrackingLink>()
            : new List<OdooTrackingLink> { new(shipment.TrackingNumber.Trim(), null) };

        // Shipped or delivered from Odoo now, inside a transaction: the caller gave the links, so no table is read
        var current = OdooShipmentTokenScope.LinksFor(shipment.Id);
        if (current != null)
            return current.Count > 0 ? current : asText;

        // Any other time (an admin's resend, nop's own pages): no transaction of the plugin's is open
        var row = await _recordRepository.Table
            .FirstOrDefaultAsync(r => r.NopOrderId == shipment.OrderId && r.ShipmentId == shipment.Id);
        if (row == null)
            return asText;

        var statusJson = await _sendRepository.Table
            .Where(send => send.NopOrderId == shipment.OrderId)
            .Select(send => send.StatusJson)
            .FirstOrDefaultAsync();

        var links = OdooTrackingLinks.FromStatus(statusJson, row.DeliveryReference, OdooTrackingLinks.ParseTable(_settings.CourierTrackingUrls));
        return links.Count > 0 ? links : asText;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Adds the token to a shipment's tokens.
    /// </summary>
    public async Task HandleEventAsync(EntityTokensAddedEvent<Shipment> eventMessage)
    {
        var shipment = eventMessage.Entity;
        if (shipment == null)
            return;

        IList<OdooTrackingLink> links;
        try
        {
            links = await GetLinksAsync(shipment);
        }
        catch (Exception ex)
        {
            // An e-mail is queued inside nop's ship and deliver: a failed lookup must not stop them
            await _logger.WarningAsync($"Odoo: the tracking links of shipment #{shipment.Id} could not be read; its tracking number is used: {ex.Message}", ex);
            links = string.IsNullOrWhiteSpace(shipment.TrackingNumber)
                ? new List<OdooTrackingLink>()
                : new List<OdooTrackingLink> { new(shipment.TrackingNumber.Trim(), null) };
        }

        eventMessage.Tokens.Add(new Token(TokenKey, OdooTrackingLinks.ToHtml(links), true));
    }

    /// <summary>
    /// Lists the token on the message template page, with nop's shipment tokens.
    /// </summary>
    public Task HandleEventAsync(AdditionalTokensAddedEvent eventMessage)
    {
        // No group given (nop's Test template page passes none) lists every token
        if (eventMessage.TokenGroups == null || !eventMessage.TokenGroups.Any() || eventMessage.TokenGroups.Contains(TokenGroupNames.ShipmentTokens))
            eventMessage.AdditionalTokens.Add($"%{TokenKey}%");

        return Task.CompletedTask;
    }

    #endregion
}
