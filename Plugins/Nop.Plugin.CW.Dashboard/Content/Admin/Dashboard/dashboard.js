/*
 * CW Dashboard.
 * - The filters reload the page with the new store, site and period.
 * - Each section card loads its content from CWDashboard/Section and then draws its chart, if it has one.
 * Chart colours are read from the stylesheet's custom properties, so the palette lives in one place.
 * `var`, not `let`, throughout: the bundler's minifier mishandles `let` in closures (CLAUDE.md §9.11).
 */
(function () {
    'use strict';

    // Read a custom property of the dashboard's root
    function cssValue(name) {
        var root = document.querySelector('.cw-dashboard') || document.documentElement;
        return getComputedStyle(root).getPropertyValue(name).trim();
    }

    // A report's address from the config div (data-orders-report-url, data-sites-report-url, …), which carries the
    // page's filters, with one parameter set (replaced, never added twice: the address already has a branchId);
    // null when the page has no such report
    function reportUrl(report, param, value) {
        var base = $('.cw-dashboard-config').data(report + 'ReportUrl');
        if (!base)
            return null;

        var url = new URL(base, window.location.href);
        if (param && value !== null && value !== undefined && value !== '')
            url.searchParams.set(param, value);
        return url.pathname + url.search;
    }

    // The links of a section that open a report (bars, legend entries, the attention bar's link): each names its
    // report, the parameter it filters by and its value (none for "Other", which opens the report unfiltered)
    function linkShares($body) {
        $body.find('a[data-report]').each(function () {
            var $link = $(this);
            var url = reportUrl($link.data('report'), $link.data('param'), $link.data('id'));
            if (url)
                $link.attr('href', url);
        });
    }

    // Point at a chart element that opens a report
    function pointer(event, elements) {
        event.native.target.style.cursor = elements.length ? 'pointer' : 'default';
    }

    // Chart.js defaults that keep the charts quiet: recessive grid, no legend box (the page draws its own)
    function baseOptions() {
        return {
            responsive: true,
            maintainAspectRatio: false,
            animation: false,
            plugins: { legend: { display: false } }
        };
    }

    function drawLine(canvas) {
        var $canvas = $(canvas);
        var labels = $canvas.data('labels');
        var values = $canvas.data('values').map(Number);
        var formatted = $canvas.data('formatted');
        var line = cssValue('--cw-dash-series-1');
        var grid = cssValue('--cw-dash-grid');
        var ink = cssValue('--cw-dash-ink-muted');
        var surface = cssValue('--cw-dash-surface');

        var options = baseOptions();
        options.interaction = { mode: 'index', intersect: false };
        options.plugins.tooltip = {
            displayColors: false,
            callbacks: { label: function (item) { return formatted[item.dataIndex]; } }
        };
        options.scales = {
            x: { grid: { display: false }, ticks: { color: ink } },
            y: {
                beginAtZero: true,
                grid: { color: grid },
                border: { display: false },
                ticks: { color: ink, maxTicksLimit: 5 }
            }
        };

        // A month opens the Orders report narrowed to it (the page's config div carries the report's address)
        var months = $canvas.data('months');
        if (months && reportUrl('orders')) {
            options.onClick = function (event, elements) {
                if (elements.length)
                    window.location.href = reportUrl('orders', 'month', months[elements[0].index]);
            };
            options.onHover = pointer;
        }

        return new Chart(canvas, {
            type: 'line',
            data: {
                labels: labels,
                datasets: [{
                    data: values,
                    borderColor: line,
                    borderWidth: 2,
                    backgroundColor: cssValue('--cw-dash-series-1-fill'),
                    fill: 'origin',
                    tension: 0.25,
                    pointRadius: 4,
                    pointHoverRadius: 6,
                    pointBackgroundColor: line,
                    pointBorderColor: surface,
                    pointBorderWidth: 2
                }]
            },
            options: options
        });
    }

    function drawDoughnut(canvas) {
        var $canvas = $(canvas);
        var values = $canvas.data('values').map(Number);
        var formatted = $canvas.data('formatted');
        var other = $canvas.data('other');

        // Fixed categorical order, never cycled: named slices take slots 1–5 in turn, "Other" is grey
        var slot = 0;
        var colours = other.map(function (isOther) {
            return isOther ? cssValue('--cw-dash-cat-other') : cssValue('--cw-dash-cat-' + (++slot));
        });

        var options = baseOptions();
        options.cutout = '68%';
        options.plugins.tooltip = {
            callbacks: {
                label: function (item) { return formatted[item.dataIndex]; }
            }
        };

        // A slice lists its category's products in the Spend by category report; "Other" (no id) opens the report
        var ids = $canvas.data('ids');
        if (ids && reportUrl('categories')) {
            options.onClick = function (event, elements) {
                if (elements.length)
                    window.location.href = reportUrl('categories', 'categoryId', ids[elements[0].index]);
            };
            options.onHover = pointer;
        }

        return new Chart(canvas, {
            type: 'doughnut',
            data: {
                labels: $canvas.data('labels'),
                datasets: [{
                    data: values,
                    backgroundColor: colours,
                    borderColor: cssValue('--cw-dash-surface'),
                    borderWidth: 2,
                    hoverOffset: 4
                }]
            },
            options: options
        });
    }

    function drawCharts($body) {
        linkShares($body);

        if (typeof Chart === 'undefined')
            return;

        $body.find('canvas.cw-dash-line').each(function () { drawLine(this); });
        $body.find('canvas.cw-dash-donut').each(function () { drawDoughnut(this); });
    }

    $(function () {
        var $filters = $('.cw-dashboard-filters');
        $filters.on('change.cwdashboard', 'select', function () {
            $filters.trigger('submit');
        });

        // A report page draws its header sections on the server: only their charts are left to draw
        drawCharts($('.cw-dashboard-report-header'));

        // The dashboard loads its sections; a report page has no section address and stops here
        var $config = $('.cw-dashboard-config');
        var url = $config.data('sectionUrl');
        if (!url)
            return;

        var errorText = $config.data('errorText');
        var filter = {
            storeId: $config.data('storeId'),
            branchId: $config.data('branchId'),
            period: $config.data('period')
        };

        // The user's collapse, expand and hide are remembered for them. AdminLTE's card widget announces each on
        // the card; bound on the card itself, which the page renders once (never replaced by a load)
        var saveStateUrl = $config.data('saveStateUrl');
        var cardEvents = {
            'collapsed.lte.cardwidget': 'Collapsed',
            'expanded.lte.cardwidget': 'Expanded',
            'removed.lte.cardwidget': 'Hidden'
        };

        function saveState(section, state) {
            $.ajax({
                url: saveStateUrl,
                type: 'POST',
                data: addAntiForgeryToken({ section: section, state: state })
            });
        }

        // Each card loads on its own, so a slow or failing section does not hold up the others
        $('.cw-dashboard-section').each(function () {
            var $card = $(this);
            var $body = $card.find('.cw-dashboard-section-body');

            $.each(cardEvents, function (eventName, state) {
                $card.off(eventName).on(eventName, function () {
                    saveState($card.data('section'), state);
                });
            });

            $.ajax({
                url: url,
                type: 'GET',
                cache: false,
                data: $.extend({ section: $card.data('section') }, filter)
            }).done(function (html) {
                $body.html(html).attr('aria-busy', 'false');
                drawCharts($body);
            }).fail(function () {
                $body.attr('aria-busy', 'false').empty()
                    .append($('<p class="text-danger mb-0"></p>').text(errorText));
            });
        });
    });
})();
