//The Odoo card of the admin order page. The card is drawn from the kept status; when that status is stale the
//card is loaded again once the page is ready, which reads Odoo first (OdooAdmin/OrderStatusCard decides whether
//to read). Refresh status forces a read, Send queues the order. URLs and texts come from the card's config div.
(function () {
    function init() {
        var $root = $('#odoo-order-status');

        if (!$root.length)
            return;

        var $cfg = $root.find('.odoo-order-status-config');
        var orderId = $cfg.data('orderId');

        function post(url, data) {
            addAntiForgeryToken(data);
            return $.ajax({ cache: false, type: 'POST', url: url, data: data });
        }

        //the result line is inside the card body, so it is found again after every refill
        function setResult(text, isError) {
            $root.find('.odoo-status-result')
                .text(text || '')
                .toggleClass('text-danger', !!isError);
        }

        function loadCard() {
            setResult($cfg.data('readingText'));

            //only the card's own markup replaces the card: an expired sign-in answers with the login page, a refused
            //card with nothing; either counts as a failed load
            return post($cfg.data('cardUrl'), { orderId: orderId })
                .then(function (html) {
                    var $card = $($.parseHTML(typeof html === 'string' ? html : ''));

                    if (!$card.filter('.odoo-status-header').length)
                        return $.Deferred().reject().promise();

                    $root.find('#odoo-order-status-body').empty().append($card);
                })
                .fail(function () {
                    setResult($cfg.data('failedText'), true);
                });
        }

        //#odoo-order-status outlives every refill of its body: clear the handlers before binding them
        $root.off('.odooStatus');

        $root.on('click.odooStatus', '.odoo-status-refresh', function () {
            var $button = $(this).prop('disabled', true);

            post($cfg.data('refreshUrl'), { id: orderId })
                .done(function (data) {
                    if (data && data.ConnectionStatus === 'Done') {
                        //a loaded card brings its own (enabled) button; after a failed load the old one is enabled again
                        loadCard()
                            .done(function () {
                                setResult(data.TestResultMessage);
                            })
                            .fail(function () {
                                $button.prop('disabled', false);
                            });
                        return;
                    }

                    setResult(data && data.TestResultMessage, true);
                    $button.prop('disabled', false);
                })
                .fail(function () {
                    setResult($cfg.data('failedText'), true);
                    $button.prop('disabled', false);
                });
        });

        $root.on('click.odooStatus', '.odoo-status-send', function () {
            var $button = $(this).prop('disabled', true);

            post($cfg.data('sendUrl'), { id: orderId })
                .done(function (data) {
                    var queued = data && data.ConnectionStatus === 'Queued';
                    setResult(data && data.TestResultMessage, !queued);

                    if (!queued)
                        $button.prop('disabled', false);
                })
                .fail(function () {
                    setResult($cfg.data('failedText'), true);
                    $button.prop('disabled', false);
                });
        });

        if ($cfg.data('readOnOpen') === true)
            loadCard();
    }

    //a ready callback runs after every footer script, nop's addAntiForgeryToken included
    $(init);
})();
