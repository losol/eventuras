---
"@eventuras/api": patch
---

Reactivating a cancelled registration while the user has another active one on the same event now returns 409 and names the active registration, instead of failing with a server error.
