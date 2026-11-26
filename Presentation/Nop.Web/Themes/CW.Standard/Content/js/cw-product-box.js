/*
    CW.Standard quantity box with -/+ (CW.Theme.Standard setting "Quantity box with -/+"): on the product cards beside
    the add-to-cart button (Views/Shared/_ProductBox.cshtml), and around the product page's quantity field
    (Views/Product/_AddToCart.cshtml). Registered once by Head.cshtml when the setting is on.

    The product page's field keeps nop's own handlers, which re-price the page on its "input" event, so every change
    made here fires that event. A card's button carries data-cw-add-url and adds the box's quantity; the product page's
    button is nop's own and posts the form, field included.

    Handlers are delegated from document, namespaced and unbound first: product boxes are re-rendered by AJAX (catalogue
    paging and filters replace the product list), and the boxes also appear on pages with no common container (home,
    product, cart), so there is no nearer element that outlives them.
*/
(function ($) {
    'use strict';

    var MIN = 1;

    function readQuantity($input) {
        var n = parseInt($input.val(), 10);
        return isNaN(n) || n < MIN ? MIN : n;
    }

    //the catalogue add-to-cart route ends with the quantity (.../{productId}/{shoppingCartTypeId}/{quantity}),
    //optionally followed by a query (?forceredirection=True): replace that last path segment
    function withQuantity(url, quantity) {
        return url.replace(/\/\d+(?=\?|$)/, '/' + quantity);
    }

    $(document)
        .off('.cwProductBox')
        .on('click.cwProductBox', '.cw-qty-minus, .cw-qty-plus', function () {
            var $input = $(this).closest('.cw-qty').find('.cw-qty-input');
            var step = $(this).hasClass('cw-qty-plus') ? 1 : -1;
            $input.val(Math.max(MIN, readQuantity($input) + step)).trigger('input');
        })
        .on('change.cwProductBox', '.cw-qty-input', function () {
            var $input = $(this);
            var quantity = String(readQuantity($input));
            if ($input.val() !== quantity)
                $input.val(quantity).trigger('input');
        })
        .on('click.cwProductBox', '.product-box-add-to-cart-button[data-cw-add-url]', function (e) {
            e.preventDefault();
            var quantity = readQuantity($(this).closest('.buttons').find('.cw-qty-input'));
            AjaxCart.addproducttocart_catalog(withQuantity($(this).data('cwAddUrl'), quantity));
        });
})(jQuery);
