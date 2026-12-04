using System.Globalization;
using Nop.Core;
using Nop.Core.Domain.Directory;
using Nop.Plugin.CW.Dashboard.Areas.Admin.Models.Sections;
using Nop.Plugin.CW.Dashboard.Services.Queries;
using Nop.Services.Catalog;
using Nop.Services.Directory;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// Formats the dashboard's amounts and folds its breakdowns.
/// </summary>
public interface IDashboardFormatter
{
    /// <summary>
    /// An amount in the primary store currency, with its symbol.
    /// </summary>
    Task<string> MoneyAsync(decimal amount);

    /// <summary>
    /// A breakdown's largest slices, the rest and the unnamed spend folded into one "Other" slice at the end.
    /// </summary>
    /// <param name="shares">The slices, any order</param>
    /// <param name="top">How many named slices to keep</param>
    /// <param name="otherName">The name of the folded slice</param>
    /// <param name="total">
    /// The total to show; null for the sum of the slices. Each slice is rounded to cents on its own, so their sum can
    /// be a cent off the period's total, which the page shows elsewhere
    /// </param>
    Task<DashboardShareChartModel> PrepareShareChartAsync(IList<DashboardShare> shares, int top, string otherName, decimal? total = null);
}

/// <inheritdoc />
public class DashboardFormatter : IDashboardFormatter
{
    #region Fields

    protected readonly CurrencySettings _currencySettings;
    protected readonly ICurrencyService _currencyService;
    protected readonly IPriceFormatter _priceFormatter;
    protected readonly IWorkContext _workContext;

    protected Currency _primaryCurrency;
    protected int? _languageId;

    #endregion

    #region Ctor

    public DashboardFormatter(CurrencySettings currencySettings,
        ICurrencyService currencyService,
        IPriceFormatter priceFormatter,
        IWorkContext workContext)
    {
        _currencySettings = currencySettings;
        _currencyService = currencyService;
        _priceFormatter = priceFormatter;
        _workContext = workContext;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public virtual async Task<string> MoneyAsync(decimal amount)
    {
        _primaryCurrency ??= await _currencyService.GetCurrencyByIdAsync(_currencySettings.PrimaryStoreCurrencyId);
        _languageId ??= (await _workContext.GetWorkingLanguageAsync()).Id;

        // No tax suffix ("Ex. GST"): every amount on the dashboard is excl. tax, and the page says so once
        return await _priceFormatter.FormatPriceAsync(amount, true, _primaryCurrency.CurrencyCode, false, _languageId.Value);
    }

    /// <inheritdoc />
    public virtual async Task<DashboardShareChartModel> PrepareShareChartAsync(IList<DashboardShare> shares, int top, string otherName,
        decimal? total = null)
    {
        var named = shares
            .Where(share => share.Id.HasValue && !string.IsNullOrEmpty(share.Name) && share.Amount != 0)
            .OrderByDescending(share => share.Amount)
            .ToList();
        var kept = named.Take(top).ToList();
        var other = shares.Sum(share => share.Amount) - kept.Sum(share => share.Amount);

        var slices = kept.Select(share => (share.Id, share.Name, share.Amount, IsOther: false)).ToList();
        if (other != 0)
            slices.Add((null, otherName, other, true));

        // Shares are of the slices' own sum, so they add up to about 100 whatever total is shown
        var sliceTotal = slices.Sum(slice => slice.Amount);
        var largest = slices.Count > 0 ? slices.Max(slice => slice.Amount) : 0;

        var model = new DashboardShareChartModel { FormattedTotal = await MoneyAsync(total ?? sliceTotal) };
        foreach (var (id, name, amount, isOther) in slices)
        {
            model.Items.Add(new DashboardShareItemModel
            {
                Id = id,
                Name = name,
                Amount = amount,
                FormattedAmount = await MoneyAsync(amount),
                Percent = sliceTotal > 0 ? (int)Math.Round(amount * 100 / sliceTotal, MidpointRounding.AwayFromZero) : 0,
                BarPercent = largest > 0 ? Math.Round(Math.Max(amount, 0) * 100 / largest, 1) : 0,
                IsOther = isOther
            });
        }

        return model;
    }

    #endregion
}

/// <summary>
/// Month labels for the monthly chart.
/// </summary>
internal static class DashboardMonthLabels
{
    /// <summary>
    /// "Jul", "Aug" … within one year; "Dec 25", "Jan 26" … when the months span two.
    /// </summary>
    public static IList<string> For(IList<DashboardMonthAmount> months, CultureInfo culture)
    {
        var format = months.Select(month => month.Year).Distinct().Count() > 1 ? "MMM yy" : "MMM";

        return months.Select(month => new DateTime(month.Year, month.Month, 1).ToString(format, culture)).ToList();
    }
}
