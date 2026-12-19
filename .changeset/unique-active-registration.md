---
'@eventuras/api': patch
---

A user can no longer end up with two active registrations for the same event when two sign-up requests arrive at once; the second now gets 409 Conflict instead of creating a duplicate. The database enforces this with a unique index on active (non-cancelled) registrations. Before adding it, the migration cancels old duplicate registrations that are Draft or Verified and have no live order, keeping one per user and event. If duplicates remain that need a decision (for example two registrations that both have orders), the migration stops and lists the event and registration ids to fix by hand.
