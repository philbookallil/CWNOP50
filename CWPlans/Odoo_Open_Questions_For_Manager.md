# Sending eStore orders to Odoo: questions still open

> For the manager. Written 2026-11-29. The Odoo team has already answered how delivery addresses, shipping and PO
> numbers travel. These are the decisions left before we can write the change. Each has our recommendation; a short
> answer under each is enough. The numbers match our working notes.
>
> **1 December:** the Odoo team's feedback on this list is recorded under each question ("Odoo's answer"). They agree
> with Q3, Q6–Q9, Q13, Q14, Q16 and Q17, and disagree with our Q5. Q5 and Q15 are rewritten below for the accountant.
> The exchange-fee product (Q6) is decided: the request to the Odoo team is in the last table.
> Their answers to Q4, Q10 and Q11 are still to come.
>
> **1 December, second batch:** answers on the exchange-fee product, GST on the print-name extra, the addon version
> and the address types are in the last section (the exchange-fee one under "Our decision"), with the four follow-up
> questions they raise and one of ours: whether subsidy should pay the print-name extra.
>
> **3 December, reminder:** everything still open went to the manager as one shared doc, "eStore to Odoo: what we are
> waiting on", numbered 1–14 (its link is kept out of this public repository). Three questions are new there: whether
> every eStore product is shipped (plugin reference §7 P20), whether any packname store collects in store (P24), and
> whether the exchange fee is GST-inclusive (P19). Q11 is settled: the eStore keeps its own rule for the branch list.
>
> **3 December, later:** question 1 there (is every eStore product shipped?) is answered from Odoo's own data. The
> product sync now ships every product unless Odoo's product type is *Service* (P20, closed). What remains to ask is
> narrower: is a service, such as a fee or a charge sold on its own, ever sold through the eStore? Only then does an
> ordinary order of services alone need a rule. It is held today for having no delivery address.
>
> **4 December:** the eStore now shows Odoo's deliveries, tracking and invoices on the order, for the customer and the
> admin, and records each delivery Odoo has finished as an eStore shipment. That goes further than Q9's "show only",
> so Q18 tells you what changed. Q19 is a gap it leaves for returns. Q20 and Q21 are for the Odoo team.
>
> **14 December:** the manager answered most of what was open, after the status e-mail of that day. The answers, what
> each settles and what is still open are in the last section, "Answers of 14 December".

## For you or the client

**Q3. Which price does Odoo record?**
The eStore can send the price the customer paid, or leave it out and let Odoo price the order from the store's
pricelist.
*Our recommendation:* send the eStore price, so Odoo's invoice matches what the customer was charged. The eStore does
not show Odoo's pricelist prices yet, so the two could differ.
*Odoo's answer:* agreed. The eStore price replaces the pricelist price line by line, so Odoo's pricelist has no effect
on eStore orders. The two systems only show the same prices once the eStore shows Odoo's, and Odoo has no method yet
for the eStore to ask for a price. **Settled:** send the eStore price.

**Q17. The extra charge for an optional print name.**
In Odoo a print name (the name embroidered or printed on an item) is either "Required (in the price)" or "Optional
(price extra)". On the test system, Summit Jacket's optional print name costs $7.50 extra; Summit Staff Polo's required
one costs nothing extra. The eStore now asks for the print name where Odoo does, but its name box carries no price, so
the eStore does not charge the $7.50. With our recommendation for Q3 (send the eStore price), Odoo would record the
jacket without it too.
Should the eStore charge the extra for an optional print name?
*Our recommendation:* yes. On a product with an optional print name, the eStore shows an "Add name (+$7.50)" choice,
and the name box appears when it is ticked. The price comes from Odoo, so it stays the same in both systems.
*Odoo's answer:* agreed. The eStore can already read the $7.50 from Odoo. Because the eStore sends its own price (Q3),
that price must include the extra, or Odoo records the jacket without it. **Settled:** the eStore charges it. (The
"Add name" choice puts the extra into the line's price, so the price sent includes it.)

**Q6. Exchange orders.**
When an employee exchanges an item, the eStore places a replacement order (often $0, sometimes with fees).
*Our recommendation:* send it like any order, with "Exchange replacement for order N" in the note, so the warehouse
ships the replacement. Receiving the returned goods into Odoo is a later step.
*Odoo's answer:* agreed, with a caution: a fee written only in the note is never invoiced. A shipping fee travels as
the delivery's fee, like any order's. An exchange fee needs its own fee product in Odoo. Receiving returns later is
standard Odoo. **Settled**, with the exchange fee on its own fee product (see "Our decision" below).

**Q7. Orders waiting for approval.**
Some stores need an approver to accept an order before it goes ahead.
*Our recommendation:* send the order to Odoo only once it is approved. A declined order is never sent.
*Odoo's answer:* agreed. **Settled.**

**Q8. The order number.**
Odoo uses the eStore order number to recognise an order. Today it is a plain number (for example 10234).
*Our recommendation:* give eStore numbers a prefix (for example `NOP-10234`), and a different one on the test site,
so test and live orders can never clash in Odoo. It is a setting in the eStore; no code is needed.
*Odoo's answer:* agreed. Set the prefix **before the first real order**: Odoo recognises a resent order by its number,
so changing the prefix later makes an order already sent look new. **Settled.**

**Q9. Should Odoo update the eStore?**
The eStore will show Odoo's deliveries, tracking links and invoices on the order, for the customer and the admin.
*Our recommendation:* show them only, for now. The eStore order itself (shipped, paid) is not changed by Odoo. Tell us
if you want more later, for example a delivered order marked complete.
*Odoo's answer:* agreed for now. **Settled.**
*4 December:* changed for shipments, so that delivered goods can be returned in the eStore. See Q18.

**Q18. The eStore now marks orders shipped from Odoo's deliveries.**
In the eStore, an item can only be returned once an eStore shipment holds it, and until now nothing made those
shipments for orders Odoo delivers. Since 4 December, each delivery Odoo marks as done becomes one eStore shipment of
the same items, dated when Odoo finished it, and is marked shipped and delivered at once. So the eStore order shows
*Shipped* or *Delivered*, the customer gets the eStore's usual "shipped" (or "ready for pickup") and "delivered" e-mails
(both together, since Odoo reports the two as one event), and the items can be returned. A card-paid order also
becomes *Complete* once all of it is delivered, as it does when an admin ships it by hand. The eStore never changes or deletes a shipment someone entered by hand, never
counts an item twice, and the invoice still changes nothing in the eStore.
This is more than Q9's "show only", which is why we tell you.
*Our recommendation:* keep it. Without it no order Odoo delivers can be returned. If two e-mails per delivery feel
like too many, the "delivered" one can be switched off with a one-line change.
**For you:** is this all right, and should both e-mails go?

**Q19. Returns of orders paid on account.**
The eStore offers returns only for orders that are *Complete* while its setting *Return requests for completed orders
only* is on (it is on in our test store). An order is *Complete* only when it is shipped **and** paid. An order on
account is never marked paid in the eStore (the company pays Odoo's invoice), so it never becomes *Complete*, and its
items cannot be returned even after Q18 marks them delivered. On the test system, order NOP-5055 was *Delivered* and
offered nothing to return until the setting was switched off.
*Our recommendation:* switch the setting off on the packname stores. The eStore's own return rules already offer only
items that have been shipped, and only once. The alternative is to mark an on-account order paid when Odoo's invoice
is paid: by hand, or by the eStore reading Odoo's "paid" (new work, since Q9 said the invoice changes nothing).
**For you:** switch the setting off, or mark these orders paid?

**Q13. Customers without a branch.**
Every order line goes to Odoo under a branch (a site of the client, synced from Odoo). A customer gets a branch when an
admin sets one or a manager adds them as a packname. A customer who signs up on the eStore's own registration page has
none, and their order cannot be sent: it waits with "The customer is in no branch".
Will any store let customers register themselves?
*Our recommendation:* if none will, nothing is needed. If one will, give that store a default branch for new
customers, so their orders go through.
*Odoo's answer:* agreed; nothing is needed on their side. A default branch must be a real branch synced from Odoo,
never a delivery address, which Odoo refuses as a branch. **Still open for you:** will any store let customers
register themselves?

**Q14. Who placed the order.**
Odoo receives the branches, the packnames (who each item is for) and the delivery addresses, but not the person who
placed the order. A manager ordering for ten staff is not named anywhere.
*Our recommendation:* put "Placed by {name}, {email}" in the order note. Tell us if Odoo staff need more than that.
*Odoo's answer:* the note is enough for now. If Odoo staff later want to search on it or print it on the label, it
becomes a field, which means a new version of the agreed format. **Settled:** the note.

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
*Odoo's answer:* agreed, and it fits: Odoo already shows a PO number as the order's reference on the invoice. They
suggest an optional order-level PO number in what the eStore sends; it becomes the reference of every order Odoo
makes from it, ahead of the packnames' PO numbers, which stay on their lines. This needs a change on their side.
**Still open for you or the client:** do you want it? If yes, we ask the Odoo team for the field.

## For the accountant

Rewritten on 1 December after the Odoo team's feedback. Q15 is the main question; its answer settles most of Q5.

**Q15. Invoices for orders already paid in the eStore.**
Odoo invoices the client company or branch. That is right when the client pays on account. When an employee pays by
card in the eStore, Odoo today only sees "Paid in the eStore" in the note, so the company could be invoiced for goods
that are already paid.
The Odoo team proposes the standard Odoo way:
- Odoo still invoices the client company.
- The eStore sends the card payment with the order (amount, reference, method), and Odoo records it against that
  invoice from an "eStore Payments" journal.
- The invoice then shows as paid, or part paid when a subsidy leaves the company's share to pay.

*Our recommendation:* agree, and confirm it. It needs a change on the Odoo side, which we ask for once you confirm.

**Q5. Subsidy, store credit, discounts and exchange fees.**
An order's lines are sent at the price before these. A note does not change what Odoo invoices, so anything that
should change the invoice must travel as a line. The Odoo team can carry an amount as a discount line or a negative
line. Which of these should change what the company is invoiced?

| Amount | What it is | *Our recommendation* |
|---|---|---|
| Subsidy | The company's own entitlement for the employee | Invoice the company in full: the subsidy is the company's share. With Q15, the employee's card payment is recorded and the subsidy is what remains to pay |
| Store credit | Money from an earlier return, already held for the customer | A negative line, so the company is not invoiced twice for it |
| Order discounts (a discount on the whole order, not on an item) | A price reduction | A discount line, so the invoice matches what was charged |
| Exchange fees | A charge for an exchange | A line on its own fee product (Odoo's answer to Q6), so it is invoiced |

Each amount on its own line is also kept in the note, so Odoo staff can see where the total comes from.

## Our decision (from the Odoo team's answers)

**Exchange fees** need their own fee product in Odoo, or they are never invoiced (Q6). The eStore plugin already has a
setting for an exchange-fee product, so this keeps the design we have: the fee travels as one line on that product.
**Decided (1 December):** yes. We ask the Odoo team to create the product and confirm the order import accepts a line
on it.
*Odoo's answer (1 December, second batch):* yes; "check that the fee product exists and, if it doesn't, generate it
in Odoo". **Still open:** who creates it. If the eStore is to create it, the live integration user needs the right to
create products, which is the opposite of Q10 (a user that creates nothing). *Our recommendation:* the Odoo team
creates the product once (or their import creates it when it is missing); the eStore only checks it is there, which
its *Run diagnostics* already does.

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

**Q20. Can a return appear among an order's deliveries?** (added 4 December)
The eStore turns each finished delivery in Odoo's order status into an eStore shipment (Q18). The status does not say
which way a transfer goes, so if goods coming back (a return in Odoo) were listed there too, the eStore would count
them as shipped.
*Our recommendation:* ask the Odoo team to confirm that the status lists outgoing deliveries only. If returns can
appear, ask them to add the transfer's direction to each delivery, and the eStore will record outgoing ones only.
Until then the harm is small: the eStore never records more of an item than the order has left to ship.

**Q21. The currency of invoices on the test system.** (added 4 December)
On the test system Odoo's invoice for NOP-5055 is in USD, while the eStore order is in AUD. The eStore shows each
invoice amount with Odoo's own currency code and never converts it, so on the test system an admin and a customer see
USD amounts beside an AUD order.
*Our recommendation:* ask the Odoo team to confirm the live company and its eStore pricelists invoice in AUD. If the
test system's USD is only a setup leftover, nothing changes on our side.

**Changes to the order format we will ask for**, once the answers above are in:

| Change | For | Waits on |
|---|---|---|
| An optional order-level PO number | Q16 | your answer to Q16 |
| A payment with the order (amount, reference, method) | Q15 | the accountant |
| Store credit and order discounts as negative or discount lines | Q5 | the accountant |
| An exchange-fee product, and a line on it accepted by the import | Q6 | who creates the product (above) |
| A way for the eStore to ask Odoo for a price | Q3, later | nothing: for when the eStore shows Odoo's prices |

## Answers of 1 December (second batch) and what is still open

**Print name extra and GST (Q17).** *Odoo's answer:* the print name's price extra includes GST. **Open:** on the
staging system it does not. There the company enters prices before tax (`account_price_include = tax_excluded`) and
the jacket's 15% sales tax is not included in its price; the $7.50 extra is on that same basis. The eStore copies the
list price and the extra into nop unchanged, so both must be on the basis nop's prices use (the dev site has *Prices
include tax* on). **Built 2026-12-23:** the product sync reads Odoo's own tax setting and converts both, whichever basis
Odoo uses, so the question no longer needs an answer.

**Addon version.** *Odoo's answer:* the addon will be 20.0.4.0.0 or higher and contains PP18c, already on their test
system and on staging. **Open:** on staging (20.0.4.0.0, checked 30 November) `estore_order_status` for an unknown
order number answers with no `contract_version`, which we agreed every answer would carry so the eStore can check the
version before sending. *To ask:* "Could you confirm `contract_version` is in every `estore_order_status` answer with
PP18c, including for an order number Odoo does not know?"

**Address types.** *Odoo's answer:* PP18c uses only two values by design, `branch_extra` and `packname`. Kind A (the
branch's own address) is the branch itself; B is `branch_extra`; C (the packname's own address) and D (the login
account's address) are both `packname`. Each is a delivery contact inside its branch, never a branch, and the kind
sent with each order is kept on the sales order for tracing. They asked whether C and D should be kept apart (a new
`customer` value). **Our answer:** `packname` for both C and D is fine; the kind already tells them apart, and the
eStore's branch sync only needs the field to be set. **Open:** their table leaves out kind **E** (an order with no
packname sent to the customer's own address), agreed on 29 November as items 15 and 17 and then marked `customer`.
*To ask:* "Does PP18c accept kind E? If it does, `packname` is fine for it too, as long as Odoo does not expect a
packname reference with it. If it does not, we need it before ordinary orders can go to a home address."

**Subsidy and the print-name extra (Q17, added 1 December after the change was built).** The eStore now charges the
$7.50 as part of the jacket line's price, so an employee's subsidy (and store credit) pays it like the rest of the
line. *To confirm:* "Should an employee's subsidy pay the print-name extra, as it pays the item?" *Our
recommendation:* yes. It is what the line costs, and how Odoo invoices subsidy is the accountant's Q5. Paying it from
the employee's own pocket instead would need the eStore to split the name's share out of every line price.

## Answers of 14 December, and what is still open

The manager answered the status e-mail of 14 December (`Odoo_Integration_Guide.md` has the state it describes). Each
answer is followed by what it settles and what it leaves open. The plugin reference's §7 carries the work items.

**Q18. Shipments from Odoo's deliveries.** *Answer:* yes, as discussed. In the discussion the manager asked for more:
the "shipped" e-mail should give the con note (and later the courier's tracking link), and "delivered" should go when
the courier confirms delivery, or after 3 days. **Settled:** keep recording shipments. **Built 2026-12-21** (reference §11): the
shipment recorded as shipped only; the con note and a tracking link in the "shipped" e-mail; delivered after a set
number of days (3). **To ask the Odoo team:** does Odoo receive proof of delivery from the courier, and can the status
answer carry a delivered date per delivery?

**Q19. Returns of orders paid on account.** *Answer:* switch the setting off. **Settled:** *Return requests for
completed orders only* is unticked on the packname stores. Nothing to build.

**Q16. The order PO number.** *Answer:* yes. **Settled.** We ask the Odoo team for the optional order-level PO number
field, and build the 4.6 box at checkout (reference P30). **2026-12-22:** the box at checkout and the approver's entry
are built. The number reaches Odoo once the Odoo team names the field.

**Q13. Customers without a branch.** *Answer:* yes, stores will let people register. The registration screen offers a
choice of branch and department, as the 4.1 eStore did, and optionally a choice of subsidy (switched on per store,
limited to the subsidies a person may choose). **Settled:** this is CW.Core work, not Odoo work: every person who
registers has a branch, so their orders can go to Odoo. The 4.1 code is in `NOP41/Nop.Plugin.TIG.Base`
(`BusinessLogic/Customers/RegisterLogic.cs`, `PrepareRegisterModel`; `Models/Customers/TIGRegisterModel.cs`;
`Views/Customer/Register.cshtml`, `Views/_Registration.cshtml`). Store self-registration was deleted from 5.00 in
phase 8 Part 1 (`CWPlans/LegacyVersions/NOP41_To_500_Gap_Analysis.md`), so it comes back as a new design (reference P32). **Done 2026-12-21:** the registration screen offers the branch
(required whenever the store has an active branch), and on stores that approve each registration the department and a
subsidy, switched on per store (`CWPlans/MultiStore_Management_Reference.md` §8i).

**Service sold on its own.** *Answer:* none is planned. **Settled:** an order of services alone needs no rule
(reference P20 closed).

**Collecting in store.** *Answer:* "What does collect orders in store mean?" **Still open; to explain:** at checkout
nop can offer "Pick up in store" instead of a delivery: the customer collects the goods at a pickup point (the store's
counter or a depot) and no courier is used. Today the eStore holds a packname order whose customer chose that, because
Odoo has not said how it takes a pickup. If no store offers pickup, pickup stays switched off and nothing is needed.

**Subsidy and the print-name extra.** *Answer:* yes, together with a dollar-value subsidy. **Settled:** subsidy (unit
or dollar) pays the extra as part of the line's price, as built. Reference P16 closed.

**Q15. Card payments on Odoo's invoice.** *Answer:* to discuss with the client. **Still open.**

**Q5. Subsidy, store credit, discounts, exchange fees.** *Answers:*
- Subsidy: the company is invoiced in full. **Settled** (our recommendation).
- Store credit: handled and used up in the eStore. If the store-credit liability also sits in Odoo, the eStore tells
  Odoo when credit is used, to reduce it. **Open:** does Odoo hold that liability? It would once returns go into Odoo
  (Q20), since an Odoo return can end in an Odoo credit note. To settle together with Q20.
- Discounts: at the cost of the company that owns Odoo, never charged on to its customer. **Settled:** the invoice
  shows the discounted price (a discount line or a lower line price), as recommended.
- Exchange fees: paid by the person exchanging, by card or another online method, and shown to them including GST.
  The fee should come from Odoo as a product, the way other products do. **Settled:** the Odoo team creates the fee
  products (below); the eStore syncs them and sends its own price per store, which replaces Odoo's default. **Open:**
  how this fits the eStore's fee rules per store (CW.Core's fee settings set the amounts today), reference P19.

**Q4. Cancelling an order.** *Answer:* not sure; explore Odoo's standard way. **Still open:** to ask the Odoo team what
standard Odoo offers. Cancelling a sales order in standard Odoo needs the right to change sales orders, which the
eStore's Odoo user does not have (Q10).

**Q10. Rights of the eStore's Odoo user.** *Answer:* "Do not understand what that means?" **To explain:** the eStore
signs in to Odoo as one Odoo user, with the access key typed into the eStore's settings. Whatever that user may do in
Odoo, anyone holding the key may do too. The eStore only needs to read stores, products and companies and to call the
two order methods of the eStore add-on. We ask the Odoo team to give the live user exactly those rights, so a leaked key
could not change or delete anything else in Odoo.

**Q11. Where the branches come from.** *Answer:* "Can I have more details on this?" **To explain:** the eStore builds
its branches from each Odoo store's linked companies and their delivery contacts. The Odoo team's document describes
another way: the contacts marked as belonging to the store. On the test system both give exactly the same branches on
all three stores. We only ask the Odoo team to confirm that the live system is set up the same way, so no branch is
missing or extra there.

**Q20. Returns among the deliveries.** *Answer:* returns should go into Odoo as Odoo returns, through Odoo's return
system. The replacement product of an exchange shows as a normal delivery and ships to the same delivery location as
other orders. **Settled:** returns and exchanges go into Odoo (reference P31, new work on both sides). **Still to ask
the Odoo team** (now more pressing): once returns exist in Odoo, they must not be listed among an order's deliveries,
or each delivery must say its direction, so the eStore records outgoing ones only (reference P27).

**Q21. Invoice currency.** *Answer:* everything will be in AUD. A new staging database is coming, set up in AUD and the
Australian region. **Settled.** When it arrives the eStore's Odoo settings (address, database, key) change and the
first sync is run again.

**GST basis of Odoo's prices.** *Answer:* "There is no such thing as live pricing, that is a Jim2 thing. We are storing
prices in NOP. We sync products and pricing over from Odoo." **Still open; to explain:** we meant the live Odoo system,
not live pricing. The question is whether the prices typed into Odoo include GST. On the test system they are before
GST, and the eStore shows prices including GST, so the sync must know which basis Odoo uses (reference P14). The new
staging database may settle it. **Built 2026-12-23** (see "GST basis" in the section below).

**The format version in every status answer.** *Answer:* not sure. **Still open:** a question for the Odoo team, not
the manager.

**Home-address orders with no packname.** Not answered. **Still open:** a question for the Odoo team.

**The exchange-fee product.** *Answer:* the Odoo team can create the fee products; the eStore's price per store
replaces the default price. **Settled.**

**Print-name extra charged once.** *Answer:* yes; a required print name is included in the price. **Settled** for the
required name. **Still to confirm with the Odoo team:** that for an optional name Odoo does not add the $7.50 again on
top of the line price, which already includes it.

## Answers of 14 December (second message), and what is still open

The manager answered the reply of 14 December: the remaining questions for the manager, and the ten questions for the
Odoo team that went with it (numbered 1–10 below as they were sent). Each answer is followed by what it settles.

**For the manager**

**Collecting in store.** *Answer:* 99% of stores will not offer pickup; a store that did would hand out from the
company's own address. **Settled:** pickup stays switched off. A packname pickup order stays held (reference P24) and
needs nothing more unless a store asks for pickup.

**Q10. Rights of the eStore's Odoo user.** *Answer:* later. **Deferred:** a go-live item (see Odoo team question 3).

**Q11. Where the branches come from.** *Answer:* yes, live is being set up that way. **Settled.**

**GST basis of Odoo's prices.** *Answer:* determine it with the new AUD staging database; the eStore should also read
the setting in Odoo that says how prices are held, and price accordingly. **Settled as a direction:** the product sync
reads Odoo's tax setting (whether a product's sales tax is included in its price) instead of assuming a basis, and
converts to nop's *Prices include tax* when they differ. **Built 2026-12-23** (reference §12). A product also gets its GST
category, and is synced only when the eStore charges the same rate as Odoo, so the customer is never billed GST twice.
**On each site,** the GST rate is set up in the eStore before the first sync (reference §12.3). **Still to do** on the new
staging: one sync and two orders, compared with Odoo's totals (reference P14).

**Store credit.** *Answer:* yes, correct (it stays in the eStore; if returns into Odoo create an Odoo credit note, the
eStore tells Odoo when credit is used). **Settled.**

**For the Odoo team**

1. **Proof of delivery and a delivered date per delivery** (Q18). *Answer:* yes, this is possible. **Settled as a
   direction:** Odoo adds a delivered date to each delivery in the status answer; the eStore marks the shipment
   delivered at that date, and the "after 3 days" rule stays as the fallback for a delivery Odoo has no date for.
   **To agree with the Odoo team:** the field's name and format (reference P33).
2. **Cancelling an order** (Q4). *Answer:* research Odoo's standard cancellation; an order already in production may not
   be cancellable, depending on its state. **Open:** a research task on our side, on Odoo 20's standard sales-order
   cancel and which states allow it (reference P22).
3. **The live integration user's rights** (Q10). *Answer:* to review: the user takes a user licence, and a real user may
   have to be used, matching the limited rights as closely as possible. **Open,** with the Odoo team.
4. **Branches on live** (Q11). *Answer:* yes, the same way; live and test will be clones. **Settled.**
5. **Returns among an order's deliveries** (Q20). *Answer:* yes. A return from the customer is checked and confirmed in
   the eStore; then the product is returned in Odoo, and put back in stock or in the reject bin location. **Settled:**
   return transfers will appear, so each delivery must carry its direction and the eStore records outgoing ones only
   (reference P27, now needed before returns go into Odoo).
6. **The format version in every status answer.** *Answer:* "Not sure what this means." **To explain:** the eStore and
   Odoo agreed a version number for the order format, so each side knows which fields the other understands. Odoo
   should report it in each status answer (`contract_version`); the test system does not yet. Until it does, an admin
   ticks *Odoo takes delivery addresses* by hand once the add-on is new enough (reference P17).
7. **A home-address order with no packname.** *Answer:* no; this should be controlled on the eStore side first, so it
   never reaches Odoo. **Settled:** Odoo will not take it. **Done 2026-12-22:** in a store
   linked to Odoo, the checkout delivers such an order only to the customer's branch; a customer without a branch
   cannot order (reference P18).
8. **The $7.50 on an optional print name.** *Answer:* yes, leave it alone; there is no format document. **Settled.**
9. **An order-level PO number in the import** (Q16). *Answer:* yes. **Settled:** the Odoo team adds the field
   (reference P30).
10. **Returns into Odoo** (Q20). *Answer:* review how Odoo 20 handles returns and work out how the eStore enters the
    data. It happens only after the eStore has confirmed the return; then the exchange's order is sent, the return is
    recorded, and the returned stock goes back in stock or to the reject bin. **Open:** a research and design task on
    our side (reference P31).
11. **New, 2026-12-23: a tax that is included in Odoo's price.** The eStore sends each line's price without tax. When the
    product's tax in Odoo is set as "included in price", does your import add the tax to the price we send? If it does
    not, the sales order is short by the GST. *Our recommendation:* the import treats our `unit_price` as before tax
    always, whatever the tax's own setting (reference P14).
