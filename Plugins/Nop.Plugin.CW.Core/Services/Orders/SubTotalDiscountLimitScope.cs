namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// Marks the window in which nop works out the tax of a packname cart, and carries the subtotal discount the order gives.
/// </summary>
/// <remarks>
/// <para>
/// Subsidy and store credit pay first, so the subtotal discount of a packname cart is limited to what is left to pay. The
/// tax provider knows nothing of that: it asks for the subtotal of the cart, whose tax is reduced by the whole discount.
/// Inside this window the subtotal is reduced by no more than the discount given.
/// </para>
/// <para>
/// <see cref="AsyncLocal{T}"/> rather than a field, because the calculation service is registered under two interfaces:
/// whoever asks for the tax and the tax provider hold two different objects in the same request.
/// </para>
/// <para>
/// <b>Begin it in the method whose callees must see it</b>, always with a <c>using</c>. An async method runs on a copy of
/// the caller's context, so a window opened inside an awaited helper is undone when that helper returns.
/// </para>
/// </remarks>
public static class SubTotalDiscountLimitScope
{
    private static readonly AsyncLocal<decimal?> _current = new();

    /// <summary>
    /// The most the subtotal discount may take off, excluding tax; null when it is not limited
    /// </summary>
    public static decimal? Current => _current.Value;

    /// <summary>
    /// Opens the window
    /// </summary>
    /// <param name="limitExclTax">The most the subtotal discount may take off, excluding tax; null for no limit</param>
    /// <returns>The window; dispose it to close it</returns>
    public static IDisposable Begin(decimal? limitExclTax)
    {
        var previous = _current.Value;
        _current.Value = limitExclTax;

        return new Scope(previous);
    }

    private sealed class Scope : IDisposable
    {
        private readonly decimal? _previous;

        public Scope(decimal? previous)
        {
            _previous = previous;
        }

        //restores rather than clears: a window without a limit is opened inside the one of the tax
        public void Dispose()
        {
            _current.Value = _previous;
        }
    }
}