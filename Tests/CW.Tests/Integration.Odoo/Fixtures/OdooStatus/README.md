# Odoo status answers: test fixtures for P21

Real answers of `estore.store/estore_order_status` from the staging instance, read on 2026-12-04 (Odoo store 2,
`contract_version` absent: P17). They are unchanged apart from indentation. Use them as the input of the status-model
and shipment-recording tests.

| File | nop order | What it shows |
|---|---|---|
| `status_NOP-5054_delivered_satchel.json` | 5054 (S00145, kind C) | One delivery, `done`, **no tracking reference**; packed by *Pack by Packname* into satchel `SAT000001`, whose con note `TESTBOX148` is the delivery's only con note. No invoice |
| `status_NOP-5055_backorder_invoiced.json` | 5055 (S00146 + S00147, kind A, two destinations of one branch) | Three `done` deliveries: `WH/OUT/00149` (S00146), `WH/OUT/00150` (S00147, the L only) and its backorder `WH/OUT/00153` (the XL, `backorder_of: "WH/OUT/00150"`). The tracking reference comes back as a con note with no boxes. One posted, unpaid invoice `INV/2026/00001` covering both sales orders |
| `status_NOP-5056_waiting_address_to_check.json` | 5056 (S00148, kind C) | A delivery still `waiting` (a state the brief does not list), `items` empty, `address_to_check: "no country"` |
| `status_not_found.json` | — (`NOP-CONTRACT-CHECK`) | `found: false`, empty lists |

Facts the answers settle:

- `line_id` is nop's `OrderItem.Id`, sent as a **string** (`"5100"`).
- A kind A delivery address has `zip` and `country` false.
- Missing values are `false`, never `null`: `tracking`, `url`, `backorder_of`, `date_done`, `po_number`, `number`.
- The invoice's `currency` is `USD` on staging while the nop orders are in AUD (the staging company's currency).
