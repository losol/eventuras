---
"@eventuras/api": minor
"@eventuras/event-sdk": minor
"@eventuras/web": minor
---

Creating an invoice now returns `feedback`: a list of items with a code, a severity (`Info` or `Warning`) and a message. When PowerOffice refuses EHF because the organization number is not registered in ELMA, the invoice is sent as PDF by email instead of failing. The admin then sees a warning with code `customer.delivery.fallback`, and the order history records it.
