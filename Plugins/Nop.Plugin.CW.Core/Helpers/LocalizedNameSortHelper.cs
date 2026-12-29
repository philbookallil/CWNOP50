namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// Sorts records by their names in a language
/// </summary>
public static class LocalizedNameSortHelper
{
    /// <summary>
    /// The records by display order, then by name; records equal in both keep their order
    /// </summary>
    /// <remarks>
    /// The names are read one after the other before the sort. An async key in <c>ThenBy</c> is not safe: .NET 10 sorts
    /// without waiting for it.
    /// </remarks>
    /// <typeparam name="T">Record type</typeparam>
    /// <param name="items">Records</param>
    /// <param name="displayOrder">Reads a record's display order</param>
    /// <param name="nameAsync">Reads a record's name in the language</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the sorted records
    /// </returns>
    public static async Task<List<T>> SortAsync<T>(IEnumerable<T> items, Func<T, int> displayOrder, Func<T, Task<string>> nameAsync)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(displayOrder);
        ArgumentNullException.ThrowIfNull(nameAsync);

        var named = new List<(T Item, string Name)>();
        foreach (var item in items)
            named.Add((item, await nameAsync(item)));

        return named
            .OrderBy(entry => displayOrder(entry.Item))
            .ThenBy(entry => entry.Name)
            .Select(entry => entry.Item)
            .ToList();
    }
}
