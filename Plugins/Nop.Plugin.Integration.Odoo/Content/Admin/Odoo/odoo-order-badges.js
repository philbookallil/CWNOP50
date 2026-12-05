//"Odoo: …" badges on nop's admin order grids (Sales -> Orders, and a customer's Orders tab). The grids are nop's:
//nothing here changes how they load, page or sort. After each draw the script asks for the badges of the orders on
//the page (one request) and appends them to the order status cell. The URL comes from the config div the
//OdooOrderListBadges widget renders; texts and titles arrive from the server and are set as text, never as HTML.
(function () {
    var GRID_IDS = ['orders-grid', 'order-grid'];
    var COLOURS = ['yellow', 'red', 'blue', 'green', 'grey'];

    function badge(item) {
        var colour = COLOURS.indexOf(item.Colour) >= 0 ? item.Colour : 'grey';

        return $('<span/>')
            .addClass('grid-report-item odoo-order-badge ' + colour)
            .attr('title', item.Title || '')
            .text(item.Text || '');
    }

    function onDraw(e, settings) {
        if (!settings || !settings.nTable || GRID_IDS.indexOf(settings.nTable.id) < 0)
            return;

        var $cfg = $('.odoo-order-badges-config').first();

        if (!$cfg.length)
            return;

        var api = new $.fn.dataTable.Api(settings);

        var column = -1;
        settings.aoColumns.forEach(function (c, i) {
            if (c.mData === 'OrderStatus')
                column = i;
        });

        if (column < 0)
            return;

        var rowByOrderId = {};
        var orderIds = [];

        api.rows({ page: 'current' }).every(function (rowIdx) {
            var data = this.data();

            if (data && data.Id) {
                rowByOrderId[data.Id] = rowIdx;
                orderIds.push(data.Id);
            }
        });

        if (!orderIds.length)
            return;

        var postData = { orderIds: orderIds };
        addAntiForgeryToken(postData);

        $.ajax({
            cache: false,
            type: 'POST',
            url: $cfg.data('url'),
            data: postData,
            traditional: true
        }).done(function (badges) {
            (badges || []).forEach(function (item) {
                var rowIdx = rowByOrderId[item.OrderId];

                //the grid may have redrawn while the request was out: only touch a row still showing that order
                if (rowIdx === undefined || !api.row(rowIdx).data() || api.row(rowIdx).data().Id !== item.OrderId)
                    return;

                var $cell = $(api.cell(rowIdx, column).node());
                $cell.find('.odoo-order-badge').remove();
                $cell.append(' ').append(badge(item));
            });
        });
    }

    //draw bubbles to the document, so one delegated handler serves both grids, however late they are created
    $(document).off('draw.dt.odooOrderBadges').on('draw.dt.odooOrderBadges', onDraw);
})();
