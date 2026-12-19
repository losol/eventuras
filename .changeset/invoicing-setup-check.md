---
'@eventuras/api': minor
'@eventuras/event-sdk': minor
---

Admins can check what an event's invoices need in the accounting system before the first invoice, with `GET /v3/events/{id}/invoicing/setup`, and create what's missing with `POST` on the same path. The response gives the event's project and each product the invoice lines would use, each with its state. The POST creates the missing project (when the organization creates projects) and products, and saves the project code on the event. It is safe to repeat. If PowerOffice refuses access to projects, the project shows as unavailable and the products are still set up.
