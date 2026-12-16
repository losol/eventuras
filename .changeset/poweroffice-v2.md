---
"@eventuras/api": minor
---

The PowerOffice integration now uses the PowerOffice Go v2 API instead of the v1 SDK. Each organization that invoices through PowerOffice needs the new secret setting `POWER_OFFICE_SUBSCRIPTION_KEY` (the product subscription key from PowerOffice's developer portal), and its application key must have v2 access. `PowerOffice__Environment` (`Production` by default, or `Demo`) replaces `PowerOffice__Mode`; `PowerOffice__TokenStoreName` is no longer read. Invoice drafts are now sales orders in PowerOffice, and the invoice id is the sales order's id.
