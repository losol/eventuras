---
"@eventuras/api": minor
"@eventuras/event-sdk": minor
---

Report PowerOffice invoices with nothing outstanding as `Settled` when the customer ledger can't be read. Payment status now needs only PowerOffice's read access to outgoing invoices. The new organization setting `POWER_OFFICE_READ_CUSTOMER_LEDGER` (off by default) reads the ledger to tell paid, credited and written-off invoices apart; if PowerOffice denies it, the invoice is reported as `Settled`. `Settled` leaves `Invoice.Paid` as it is and records `invoice.payment.settled`. The event refresh (`EventInvoicePaymentStatusDto`) gets a `settled` count.
