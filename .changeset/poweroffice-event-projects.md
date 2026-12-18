---
'@eventuras/api': minor
---

With the new `POWER_OFFICE_CREATE_PROJECTS` organization setting on, invoicing an event without a project code finds or creates its PowerOffice project (`EV-{event id}`, prefix set by `POWER_OFFICE_PROJECT_CODE_PREFIX`), tags the sales order with it and saves the code on the event.
