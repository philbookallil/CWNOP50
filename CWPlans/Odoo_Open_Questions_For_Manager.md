# Sending eStore orders to Odoo: questions still open

> For the manager. Written 2026-11-29. The Odoo team has already answered how delivery addresses, shipping and PO
> numbers travel. These are the decisions left before we can write the change. Each has our recommendation; a short
> answer under each is enough. The numbers match our working notes.

## For you or the client

**Q3. Which price does Odoo record?**
The eStore can send the price the customer paid, or leave it out and let Odoo price the order from the store's
pricelist.
*Our recommendation:* send the eStore price, so Odoo's invoice matches what the customer was charged. The eStore does
not show Odoo's pricelist prices yet, so the two could differ.

**Q17. The extra charge for an optional print name.**
In Odoo a print name (the name embroidered or printed on an item) is either "Required (in the price)" or "Optional
(price extra)". On the test system, Summit Jacket's optional print name costs $7.50 extra; Summit Staff Polo's required
one costs nothing extra. The eStore now asks for the print name where Odoo does, but its name box carries no price, so
the eStore does not charge the $7.50. With our recommendation for Q3 (send the eStore price), Odoo would record the
jacket without it too.
Should the eStore charge the extra for an optional print name?
*Our recommendation:* yes. On a product with an optional print name, the eStore shows an "Add name (+$7.50)" choice,
and the name box appears when it is ticked. The price comes from Odoo, so it stays the same in both systems.

**Q6. Exchange orders.**
When an employee exchanges an item, the eStore places a replacement order (often $0, sometimes with fees).
*Our recommendation:* send it like any order, with "Exchange replacement for order N" in the note, so the warehouse
ships the replacement. Receiving the returned goods into Odoo is a later step.

**Q7. Orders waiting for approval.**
Some stores need an approver to accept an order before it goes ahead.
*Our recommendation:* send the order to Odoo only once it is approved. A declined order is never sent.

**Q8. The order number.**
Odoo uses the eStore order number to recognise an order. Today it is a plain number (for example 10234).
*Our recommendation:* give eStore numbers a prefix (for example `NOP-10234`), and a different one on the test site,
so test and live orders can never clash in Odoo. It is a setting in the eStore; no code is needed.

**Q9. Should Odoo update the eStore?**
The eStore will show Odoo's deliveries, tracking links and invoices on the order, for the customer and the admin.
*Our recommendation:* show them only, for now. The eStore order itself (shipped, paid) is not changed by Odoo. Tell us
if you want more later, for example a delivered order marked complete.

**Q13. Customers without a branch.**
Every order line goes to Odoo under a branch (a site of the client, synced from Odoo). A customer gets a branch when an
admin sets one or a manager adds them as a packname. A customer who signs up on the eStore's own registration page has
none, and their order cannot be sent: it waits with "The customer is in no branch".
Will any store let customers register themselves?
*Our recommendation:* if none will, nothing is needed. If one will, give that store a default branch for new
customers, so their orders go through.

**Q14. Who placed the order.**
Odoo receives the branches, the packnames (who each item is for) and the delivery addresses, but not the person who
placed the order. A manager ordering for ten staff is not named anywhere.
*Our recommendation:* put "Placed by {name}, {email}" in the order note. Tell us if Odoo staff need more than that.

**Q16. Bring back the order PO number of the 4.6 eStore.**
In the 4.6 eStore every order had one PO number (the "customer reference"), typed in a box at checkout. Each store
chose whether to use it and whether it was required. When the order was for a single packname, the box was filled in
with that packname's PO number and the customer could change it. When an order needed approval, the store could let the
approver type it on the approval page instead. It worked the same for orders with and without packnames, and it went
to Jim2 as the order's reference.
The new eStore has none of this. Its only PO number is the one stored on each packname: it reaches Odoo per order line,
and an order without packnames has none.
Should the new eStore have the 4.6 order PO number again?
*Our recommendation:* yes, as 4.6 had it: a box at checkout for the whole order, switched on and made required per
store, filled in from the packname's PO number when the order has one packname, and optionally typed by the approver.
It is sent to Odoo as the order's PO number. Each packname's own PO number stays on its order lines, so an order for
several packnames still shows them.

## For the accountant

**Q5. Subsidy, store credit, discounts and exchange fees.**
Odoo has no fields for these. Today the eStore writes the amounts into the order note.
*Our recommendation:* keep them in the note for now, and change it if the accountant needs them elsewhere.

**Q15. Invoices for orders already paid in the eStore.**
Odoo invoices the client company or branch. That is right when the client pays on account. When an employee has
paid by card in the eStore, Odoo only sees "Paid in the eStore" in the note, so the company could be invoiced for goods
that are already paid.
*Our recommendation:* ask the accountant how Odoo should handle these orders, for example a mark that the order is
paid, or the payment recorded against the invoice. We then ask the Odoo team for it.

## To pass to the Odoo team

**Q4. Cancelling an order.**
Odoo has no way for the eStore to cancel an order it has already sent.
*Our recommendation:* ask them for a cancel method. Until then, a cancelled eStore order is cancelled by hand in
Odoo, and the eStore flags it on its Odoo orders page so staff know to do it.

**Q10. Rights of the eStore's Odoo user on the live system.**
The new design needs no rights to create anything in Odoo: only to read the catalogue and call the two order methods.
*Our recommendation:* ask them to confirm the live user has exactly that, and nothing more.

**Q11. Where the branches come from.**
The eStore builds its list of branches from each store's linked companies and their delivery contacts. Odoo's
document lists them another way.
*Our recommendation:* ask them to confirm the two give the same branches.
*Checked on the test system (30 November):* both ways give exactly the same branches on all three test stores, so
nothing changes on our side. The question to the Odoo team is only whether that holds on the live system too.
