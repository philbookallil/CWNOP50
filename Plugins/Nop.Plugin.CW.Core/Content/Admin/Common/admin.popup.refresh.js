//Closes a CW admin popup once its save has succeeded and refreshes the page that opened it, as the popup's
//.cw-popup-refresh div says (Areas/Admin/Views/Shared/_PopupRefresh.cshtml). The ids and names on the div come from
//the link that opened the popup, so they are only ever used to look an element up, and only the kind of element a
//popup refreshes is touched: a hidden button is clicked, a hidden field is set, an element shows a name as text.
//Nothing on the div is run as script.
(function () {
    var config = document.querySelector('.cw-popup-refresh');
    if (!config)
        return;

    var settings = config.dataset;
    var opener = window.opener;

    try {
        if (opener && !opener.closed) {
            var openerDocument = opener.document;

            //the name is text: textContent, never innerHTML, as the attribute arrives decoded
            if (settings.nameElementId) {
                var nameElement = openerDocument.getElementById(settings.nameElementId);
                if (nameElement)
                    nameElement.textContent = settings.name || '';
            }

            //through the opener's jQuery, so the handlers it bound to the field's change event run
            if (settings.valueElementId) {
                var valueElement = openerDocument.getElementById(settings.valueElementId);
                if (valueElement && valueElement.tagName === 'INPUT' && valueElement.type === 'hidden')
                    opener.jQuery(valueElement).val(settings.value || '').trigger('change');
            }

            var button = null;
            if (settings.formId) {
                var form = openerDocument.forms.namedItem(settings.formId);
                if (form && settings.buttonName)
                    button = form.elements.namedItem(settings.buttonName);
            }
            else if (settings.buttonId)
                button = openerDocument.getElementById(settings.buttonId);

            //every page that opens a popup refreshes through a hidden button; a list (several controls of one name)
            //or a visible control is left alone
            if (button && button.tagName === 'BUTTON' && opener.getComputedStyle(button).display === 'none')
                button.click();
        }
    }
    catch (e) {
    }

    window.close();
})();
