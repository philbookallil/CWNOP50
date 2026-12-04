/*
 * CW Dashboard reports: the renderers of the report grids' cells.
 * nop's grid calls a RenderCustom function by its name (CLAUDE.md §9.15), so they live in one namespace. Every text
 * from a row is escaped before it reaches the page; the order address comes from the page's config div.
 * `var`, not `let`, throughout: the bundler's minifier mishandles `let` in closures (CLAUDE.md §9.11).
 */
window.CWDashboardReports = window.CWDashboardReports || (function () {
    'use strict';

    function escape(text) {
        return $('<div></div>').text(text == null ? '' : String(text)).html();
    }

    // The address of nop's order page for an id: the config div holds the page of order 0 (or nothing for a user
    // who may not open orders)
    function orderUrl(orderId) {
        var url = $('.cw-dashboard-config').data('orderUrl');
        return url ? String(url).replace(/\/0$/, '/' + encodeURIComponent(orderId)) : null;
    }

    // A report's address from the config div, with one parameter set (as dashboard.js builds its chart links)
    function reportUrl(report, param, value) {
        var base = $('.cw-dashboard-config').data(report + 'ReportUrl');
        if (!base)
            return null;

        var url = new URL(base, window.location.href);
        url.searchParams.set(param, value);
        return url.pathname + url.search;
    }

    function link(url, text) {
        return url ? '<a href="' + escape(url) + '">' + escape(text) + '</a>' : escape(text);
    }

    return {
        render: {
            // A site opens the Orders report for it; the spend with no site has no report of its own
            site: function (data, type, row) {
                return link(row.BranchId ? reportUrl('orders', 'branchId', row.BranchId) : null, data);
            },

            // A category lists its products (0: the products in no category)
            category: function (data, type, row) {
                return link(reportUrl('categories', 'categoryId', row.CategoryId), data);
            },

            orderNumber: function (data, type, row) {
                var url = orderUrl(row.OrderId);
                return url ? '<a href="' + escape(url) + '">' + escape(data) + '</a>' : escape(data);
            },

            // An order late to ship: a badge with its word (empty for one that is not)
            late: function (data) {
                return data ? '<span class="badge badge-danger">' + escape(data) + '</span>' : '';
            },

            // The status as a badge in its colour, always with its name
            status: function (data, type, row) {
                var colour = /^(warning|info|success|danger)$/.test(row.StatusClass) ? row.StatusClass : 'secondary';
                return '<span class="badge badge-' + colour + '">' + escape(data) + '</span>';
            }
        }
    };
})();
