namespace Nop.Plugin.Integration.Odoo.Domain;

/// <summary>
/// Where the send of one nop order stands. An order with no <see cref="OdooOrderSend"/> row was never tried.
/// </summary>
public enum OdooOrderSendState
{
    /// <summary>Not sent: something the order needs is missing in nop, in the settings or in Odoo. The message says
    /// what; every run checks it again.</summary>
    Held = 10,

    /// <summary>The send did not reach Odoo, or Odoo failed (a network error, a timeout, HTTP 5xx). Tried again
    /// later.</summary>
    Failed = 20,

    /// <summary>Odoo refused the order (HTTP 4xx). The message is Odoo's; sent again only from the Orders page,
    /// after the data is fixed.</summary>
    Refused = 30,

    /// <summary>Odoo took the order. Never sent again; its status is read.</summary>
    Sent = 40
}
