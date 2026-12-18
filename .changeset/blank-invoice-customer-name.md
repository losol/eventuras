---
'@eventuras/api': patch
---

Invoicing no longer fails with "Customer name is required" when the payer's name is blank. A blank name or email on the order or the registration, such as the empty name a new order starts with or a payer field left empty in the form, now falls back to the participant, as a missing one already did.
