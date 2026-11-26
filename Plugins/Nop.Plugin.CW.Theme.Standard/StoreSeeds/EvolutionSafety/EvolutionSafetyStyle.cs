using Nop.Plugin.CW.Theme.Standard.Domain;

namespace Nop.Plugin.CW.Theme.Standard.StoreSeeds.EvolutionSafety;

/// <summary>
/// The Evolution Safety store's look, as values only: what <see cref="EvolutionSafetySeed"/> writes once to the store
/// named <see cref="StoreName"/>. Every value is written as that store's own (store-specific) setting.
/// </summary>
internal static class EvolutionSafetyStyle
{
    #region Store and marker

    /// <summary>The store's name; matched with spaces at the ends and capitals ignored</summary>
    public const string StoreName = "Evolution Safety";

    /// <summary>
    /// The all-stores setting that records the seed has run (its value is the store's id). While it exists the seed
    /// never runs again; deleting it and restarting the site applies the look again, over whatever the store has
    /// </summary>
    public const string AppliedMarkerKey = "cw.storeseed.evolutionsafety.appliedtostoreid";

    /// <summary>The theme the values are made for, set as the store's theme</summary>
    public const string Theme = "CW.Standard";

    #endregion

    #region CW Theme settings

    public const string PrimaryColor = "275cab";
    public const string PrimaryTintColor = "e9eff8";
    public const string DarkColor = "262627";

    /// <summary>The quantity box's green</summary>
    public const string SuccessColor = "5bc236";

    public const int ButtonRadius = 5;
    public const int CornerRadius = 16;

    /// <summary>A key of the font catalogue (CwFontCatalogue)</summary>
    public const string FontFamily = "poppins";

    /// <summary>The catalogue section's layout: centred cards, subcategories as tiles</summary>
    public const string CatalogSection = "catalog";
    public const string CatalogLayout = "centred";

    #endregion

    #region CW Standard theme settings

    public const PageWidth PageWidthValue = PageWidth.Wide;
    public const HeaderStyle HeaderStyleValue = HeaderStyle.Dark;
    public const NavBarStyle NavBarStyleValue = NavBarStyle.Brand;
    public const FooterStyle FooterStyleValue = FooterStyle.Dark;
    public const bool HomeCategoriesBand = true;
    public const bool QuantityBox = true;

    #endregion

    #region nop settings

    public const bool ShowSkuOnCatalogPages = true;
    public const bool CompareProductsEnabled = false;
    public const bool DisplayTaxSuffix = true;

    #endregion

    #region Logo

    public const string LogoMimeType = "image/png";
    public const string LogoSeoFilename = "evolution-logo";
    public const string LogoAlt = "Evolution Safety & Workwear";

    /// <summary>The logo (white lettering for the dark header), PNG as Base64; line breaks are ignored when decoded</summary>
    public const string LogoBase64 = """
        iVBORw0KGgoAAAANSUhEUgAAAUAAAABQCAYAAABoMayFAAAAGXRFWHRTb2Z0d2FyZQBBZG9iZSBJbWFnZVJlYWR5ccllPAAAAyZpVFh0WE1MOmNvbS5h
        ZG9iZS54bXAAAAAAADw/eHBhY2tldCBiZWdpbj0i77u/IiBpZD0iVzVNME1wQ2VoaUh6cmVTek5UY3prYzlkIj8+IDx4OnhtcG1ldGEgeG1sbnM6eD0i
        YWRvYmU6bnM6bWV0YS8iIHg6eG1wdGs9IkFkb2JlIFhNUCBDb3JlIDkuMS1jMDAyIDc5LmRiYTNkYTNiNSwgMjAyMy8xMi8xNS0xMDo0MjozNyAgICAg
        ICAgIj4gPHJkZjpSREYgeG1sbnM6cmRmPSJodHRwOi8vd3d3LnczLm9yZy8xOTk5LzAyLzIyLXJkZi1zeW50YXgtbnMjIj4gPHJkZjpEZXNjcmlwdGlv
        biByZGY6YWJvdXQ9IiIgeG1sbnM6eG1wPSJodHRwOi8vbnMuYWRvYmUuY29tL3hhcC8xLjAvIiB4bWxuczp4bXBNTT0iaHR0cDovL25zLmFkb2JlLmNv
        bS94YXAvMS4wL21tLyIgeG1sbnM6c3RSZWY9Imh0dHA6Ly9ucy5hZG9iZS5jb20veGFwLzEuMC9zVHlwZS9SZXNvdXJjZVJlZiMiIHhtcDpDcmVhdG9y
        VG9vbD0iQWRvYmUgUGhvdG9zaG9wIDI1LjYgKFdpbmRvd3MpIiB4bXBNTTpJbnN0YW5jZUlEPSJ4bXAuaWlkOjMyNjQyNzU1MUJDRjExRUZCOUREQUQx
        N0U5ODgwRjU3IiB4bXBNTTpEb2N1bWVudElEPSJ4bXAuZGlkOjMyNjQyNzU2MUJDRjExRUZCOUREQUQxN0U5ODgwRjU3Ij4gPHhtcE1NOkRlcml2ZWRG
        cm9tIHN0UmVmOmluc3RhbmNlSUQ9InhtcC5paWQ6MzI2NDI3NTMxQkNGMTFFRkI5RERBRDE3RTk4ODBGNTciIHN0UmVmOmRvY3VtZW50SUQ9InhtcC5k
        aWQ6MzI2NDI3NTQxQkNGMTFFRkI5RERBRDE3RTk4ODBGNTciLz4gPC9yZGY6RGVzY3JpcHRpb24+IDwvcmRmOlJERj4gPC94OnhtcG1ldGE+IDw/eHBh
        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
        """;

    #endregion

    #region Custom CSS

    /// <summary>The store's one-off rules, beyond what the settings can express</summary>
    public const string CustomCss = """
        /* Evolution Safety - store one-offs (the rest comes from the CW Theme and CW Standard theme settings) */

        /* breadcrumb in a light grey bar */
        .breadcrumb { background: #f2f2f2; border-radius: 10px; padding: 12px 18px; }

        /* page title: plain and larger */
        .page-title { border-bottom: 0; padding: 0; }
        .page-title h1 { font-size: 32px; font-weight: 600; color: #333; padding-bottom: 0; }
        .page-title h1::after { display: none; }

        /* side column: one grey panel holding the blocks */
        .side-2 { background: #f3f3f3; border-radius: 10px; padding: 15px; }
        .side-2 .block { background: transparent; border: 0; box-shadow: none; padding: 0; margin: 0 0 20px; }
        .side-2 .block .title { background: transparent; border: 0; padding: 0 0 12px; font-size: 16px; font-weight: 600; }

        /* category menu: white rows, the current category in the primary colour, subcategories indented */
        .block-category-navigation .list li { background: none; margin: 0; padding: 0; }
        .block-category-navigation .list li a::before { display: none; }
        .block-category-navigation .list li a { display: block; background: #fff; border-radius: 4px; margin: 0 0 5px; padding: 12px 15px; font-size: 14px; font-weight: 500; color: #000; }
        .block-category-navigation .list li.active > a { background: var(--cws-primary); color: #fff; }
        .block-category-navigation .sublist { margin: 0 0 0 12px; padding: 0; }

        /* view / sort / display bar: slim and grey, borderless selects */
        .product-selectors { background: #efefef; border: 0; border-radius: 4px; padding: 5px 6px; box-shadow: none; }
        .product-selectors select { border: 0; height: 30px; padding: 0 25px 0 10px; }

        /* catalogue cards and tiles: 10px corners (the store's corner radius stays 16px for the home tiles and product photos) */
        .item-box .product-item, .item-box .sub-category-item, .sub-category-grid .item-box .picture { border-radius: 10px; }

        /* solid add-to-cart button on the product cards */
        .product-box-add-to-cart-button { background: var(--cws-primary) !important; border-color: var(--cws-primary) !important; color: #fff !important; }

        /* home category titles in capitals */
        .cw-featured-categories .cw-section-title, .cw-featured-categories .item-box .title a { text-transform: uppercase; }

        /* ---- product page ---- */

        /* details column without a box; large bold title */
        .product-details-page .overview { background: none; border: 0; box-shadow: none; padding: 0; }
        .product-details-page .product-name { border-bottom: 0; padding: 0; margin-bottom: 20px; }
        .product-details-page .product-name h1 { font-size: 40px; font-weight: 700; color: #333; padding-bottom: 0; }
        .product-details-page .product-name h1::after { display: none; }
        .product-details-page .product-price span { font-size: 32px; font-weight: 600; }

        /* price, quantity and add to cart on one row */
        .product-details-page .overview .prices { display: inline-block; vertical-align: middle; margin: 0 30px 0 0; }
        .product-details-page .overview .add-to-cart { display: inline-block; vertical-align: middle; margin: 0; }
        .product-details-page .add-to-cart-panel { margin: 0; }
        /* add to cart: as tall as the quantity box, normal case, cart icon */
        .product-details-page .add-to-cart-panel { gap: 10px; }
        .product-details-page .add-to-cart-button { display: inline-flex; align-items: center; justify-content: center; gap: 10px; height: 52px; padding: 0 40px; font-size: 18px; text-transform: none; border-radius: 6px; }
        .product-details-page .add-to-cart-button::before { content: ""; width: 18px; height: 18px; background-color: currentColor; -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M7 18c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2zM1 2v2h2l3.6 7.6-1.35 2.4c-.16.3-.25.6-.25 1 0 1.1.9 2 2 2h12v-2H7.4c-.14 0-.25-.1-.25-.25l.03-.12.9-1.63h7.45c.75 0 1.4-.4 1.75-1l3.58-6.5A1 1 0 0 0 20 4H5.2l-.94-2H1zm16 16c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2z'/%3E%3C/svg%3E") center / contain no-repeat; mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M7 18c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2zM1 2v2h2l3.6 7.6-1.35 2.4c-.16.3-.25.6-.25 1 0 1.1.9 2 2 2h12v-2H7.4c-.14 0-.25-.1-.25-.25l.03-.12.9-1.63h7.45c.75 0 1.4-.4 1.75-1l3.58-6.5A1 1 0 0 0 20 4H5.2l-.94-2H1zm16 16c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2z'/%3E%3C/svg%3E") center / contain no-repeat; }

        /* wishlist / compare / email: small grey icon squares (one masked icon instead of the two-state sprite) */
        .product-details-page .overview-buttons { display: flex; gap: 5px; }
        .product-details-page .overview-buttons > div { width: auto; margin: 0; } /* the base makes each button's wrapper 80% wide on phones */
        .product-details-page .overview-buttons .add-to-wishlist-button, .product-details-page .overview-buttons .add-to-compare-list-button, .product-details-page .overview-buttons .email-a-friend-button { position: relative; width: 45px; height: 45px; padding: 0 !important; font-size: 0; background-image: none !important; background-color: #f3f3f3 !important; border: 1px solid #f3f3f3 !important; border-radius: 3px; }
        .product-details-page .overview-buttons .add-to-wishlist-button::before, .product-details-page .overview-buttons .add-to-compare-list-button::before, .product-details-page .overview-buttons .email-a-friend-button::before { content: ""; position: absolute; inset: 0; margin: auto; width: 18px; height: 18px; background-color: #000; -webkit-mask-position: center; mask-position: center; -webkit-mask-size: contain; mask-size: contain; -webkit-mask-repeat: no-repeat; mask-repeat: no-repeat; }
        .product-details-page .overview-buttons button:hover { background-color: #e6e6e6 !important; border-color: #e6e6e6 !important; }
        .product-details-page .overview-buttons .add-to-wishlist-button::before { -webkit-mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M22 9.24l-7.19-.62L12 2 9.19 8.63 2 9.24l5.46 4.73L5.82 21 12 17.27 18.18 21l-1.63-7.03L22 9.24zM12 15.4l-3.76 2.27 1-4.28-3.32-2.88 4.38-.38L12 6.1l1.71 4.04 4.38.38-3.32 2.88 1 4.28L12 15.4z'/%3E%3C/svg%3E"); mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M22 9.24l-7.19-.62L12 2 9.19 8.63 2 9.24l5.46 4.73L5.82 21 12 17.27 18.18 21l-1.63-7.03L22 9.24zM12 15.4l-3.76 2.27 1-4.28-3.32-2.88 4.38-.38L12 6.1l1.71 4.04 4.38.38-3.32 2.88 1 4.28L12 15.4z'/%3E%3C/svg%3E"); }
        .product-details-page .overview-buttons .add-to-compare-list-button::before { -webkit-mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M7 6h11l-3-3 1.4-1.4L21.8 7l-5.4 5.4L15 11l3-3H7V6zm10 12H6l3 3-1.4 1.4L2.2 17l5.4-5.4L9 13l-3 3h11v2z'/%3E%3C/svg%3E"); mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M7 6h11l-3-3 1.4-1.4L21.8 7l-5.4 5.4L15 11l3-3H7V6zm10 12H6l3 3-1.4 1.4L2.2 17l5.4-5.4L9 13l-3 3h11v2z'/%3E%3C/svg%3E"); }
        .product-details-page .overview-buttons .email-a-friend-button::before { -webkit-mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M20 4H4c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V6c0-1.1-.9-2-2-2zm0 4l-8 5-8-5V6l8 5 8-5v2z'/%3E%3C/svg%3E"); mask-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M20 4H4c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V6c0-1.1-.9-2-2-2zm0 4l-8 5-8-5V6l8 5 8-5v2z'/%3E%3C/svg%3E"); }

        /* sections below the details: full-width primary-colour heading bars over bordered bodies */
        .product-details-page .cw-description-box { margin-top: 30px; }
        .product-details-page .full-description { border: 1px solid #eee; padding: 35px 25px; margin: 0; }
        .product-details-page .cw-description-box .title, .product-details-page .product-specs-box .title, .product-details-page .product-tags-box .title, .product-details-page .write-review .title, .product-details-page .product-review-list .title { background: var(--cws-primary); color: #fff; border: 1px solid var(--cws-primary); padding: 15px 20px; margin: 0; font-size: 18px; font-weight: 600; border-radius: 0; }
        .product-details-page .product-specs-box .title strong, .product-details-page .write-review .title strong { color: inherit; }
        .product-details-page .product-specs-box .table-wrapper { border: 1px solid #eee; border-top: 0; padding: 25px; }
        .product-details-page .write-review .form-fields { border: 1px solid #eee; border-top: 0; }

        /* also purchased / related products: large plain heading */
        .product-details-page .also-purchased-products-grid .title, .product-details-page .related-products-grid .title { font-size: 26px; font-weight: 600; text-transform: capitalize; padding: 30px 0; border: 0; background: none; }

        /* ---- header search ---- */
        /* one white rounded box with a magnifier, the button set inside it; up to 500 px, centred in the header row */
        .cw-header .header-lower .search-box.store-search-box { max-width: 500px; margin: 0 auto; }
        .cw-header .header-lower .search-box form { position: relative; display: flex; flex-wrap: nowrap; height: 50px; box-sizing: border-box; background: #fff; border: 1px solid #eaeaea; border-radius: 8px; padding: 4px; } /* nowrap: on phones the base wraps the form and makes the field full width */
        .cw-header .header-lower .search-box form::before { content: ""; position: absolute; left: 18px; top: 50%; width: 20px; height: 20px; margin-top: -10px; background-color: #9aa0ab; pointer-events: none; -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M15.5 14h-.79l-.28-.27A6.47 6.47 0 0 0 16 9.5 6.5 6.5 0 1 0 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z'/%3E%3C/svg%3E") center / contain no-repeat; mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='M15.5 14h-.79l-.28-.27A6.47 6.47 0 0 0 16 9.5 6.5 6.5 0 1 0 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z'/%3E%3C/svg%3E") center / contain no-repeat; }
        .cw-header .header-lower .search-box input.search-box-text { flex: 1 1 0%; width: 0; min-width: 0; height: 100%; border: 0; border-radius: 0; background: transparent; padding: 0 12px 0 42px; font-size: 14px; color: #71788b; }
        .cw-header .header-lower .search-box .search-box-text:focus { outline: none; }
        .cw-header .header-lower .search-box form:focus-within { border-color: var(--cws-primary); }
        .cw-header .header-lower .search-box .search-box-button { flex: 0 0 auto; height: 100%; padding: 0 28px; border-radius: 5px !important; text-transform: none; font-size: 14px; }
        """;

    #endregion
}
