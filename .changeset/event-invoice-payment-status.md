---
'@eventuras/api': minor
'@eventuras/event-sdk': minor
---

Org admins can refresh the payment status of all of an event's invoices at once with `POST /v3/events/{id}/invoices/payment-status/refresh`. Each invoice sent to the accounting system is checked in turn; one that fails is reported with its error and does not stop the rest. The response counts the invoices per state, changed and failed, and lists each invoice's result.
