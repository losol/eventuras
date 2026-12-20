---
'@eventuras/api': patch
---

Invoicing an order that can't be invoiced now returns 400 with the reason in `detail`, naming the order ("Order 65 has no order lines.", "... has no registration/event/user.", different payment methods, no orders), instead of a 500. Other `InvalidOperationServiceException` errors also carry their message in `detail` (no longer under `errors[""]`). Unhandled 500s include `correlationId` (as well as `traceId`) in the Problem Details body, and `GET /v3/invoices/{id}` for an unknown invoice returns 404 instead of 500.
