---
'@eventuras/web': minor
---

The economy tab on the event admin page is now a working invoice view: a one-line summary
replaces the tiles, filter tabs narrow the table to drafts, orders ready to invoice, unpaid or
paid invoices and cancellations, and each order is a row with payer, payment method, amount and
invoice status that opens the order drawer. Rows flag a missing payer, EHF without an org number
and open orders on cancelled registrations. Drafts can be verified per row or all at once. The
event page now loads every registration, not only the first 100.
