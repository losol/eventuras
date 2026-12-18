---
'@eventuras/api': minor
'@eventuras/event-sdk': minor
---

Admins can refresh an invoice's payment status from the accounting system with `POST /v3/invoices/{id}/payment-status/refresh`, which reports NotSent, Unpaid, Paid, Credited, WrittenOff or Reversed (PowerOffice for now) and updates the invoice's paid flag to match, so a credited invoice no longer shows as paid.
