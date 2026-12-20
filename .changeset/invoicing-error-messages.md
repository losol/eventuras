---
'@eventuras/web': patch
---

Invoicing now says why an order can't be invoiced. A rejected order shows the API's reason (for example "Order 65 has no order lines."), and a server error shows a short "Something went wrong" with a reference to quote to support, instead of the generic ASP.NET text. In the invoicing wizard, an order whose check fails gets the reason on its own card while the admin carries on with the rest, and results are shown inline rather than as toasts that covered the drawer's buttons. After an invoice is sent, the next one waiting is scrolled into view. Orders without order lines are flagged "No order lines" in the economy tab's review list, skipped by "Verify all", and can't be picked in the wizard.
