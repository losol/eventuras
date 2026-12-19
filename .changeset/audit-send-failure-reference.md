---
"@eventuras/api": patch
---

Keep PowerOffice's own error text out of the audit log when an invoice can't be sent. The log entry now gives a known reason and a correlation id for finding the details in the system logs.
