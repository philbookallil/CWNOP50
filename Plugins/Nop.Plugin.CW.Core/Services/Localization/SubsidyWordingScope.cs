namespace Nop.Plugin.CW.Core.Services.Localization;

/// <summary>
/// Marks the window in which a text is prepared for a customer of a store, whichever address the site is open on.
/// </summary>
/// <remarks>
/// <para>
/// A page uses the word of the store it is opened on. An e-mail or an invoice cannot: staff may print or send it from
/// another store's address, and a scheduled task runs on the first store's. Inside this window the word is the one of the
/// store the text is for.
/// </para>
/// <para>
/// <b>Begin it in the method whose callees must see it</b>, always with a <c>using</c>. An async method runs on a copy of
/// the caller's context, so a window opened inside an awaited helper is undone when that helper returns.
/// </para>
/// </remarks>
public static class SubsidyWordingScope
{
    private static readonly AsyncLocal<int?> _currentStoreId = new();

    /// <summary>
    /// The store the text is prepared for, or null outside the window
    /// </summary>
    public static int? CurrentStoreId => _currentStoreId.Value;

    /// <summary>
    /// Opens the window for one store
    /// </summary>
    /// <param name="storeId">The store the text is prepared for</param>
    /// <returns>The window; dispose it to close it</returns>
    public static IDisposable Begin(int storeId)
    {
        var previous = _currentStoreId.Value;
        _currentStoreId.Value = storeId;

        return new Scope(previous);
    }

    private sealed class Scope : IDisposable
    {
        private readonly int? _previous;

        public Scope(int? previous)
        {
            _previous = previous;
        }

        //restores rather than clears: the order codes of an e-mail open their own window inside the e-mail's
        public void Dispose()
        {
            _currentStoreId.Value = _previous;
        }
    }
}
