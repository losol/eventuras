---
"@eventuras/api": patch
---

Check access to the requested notification in `GET /v3/notifications/{id}`, `GET /v3/notifications/{id}/recipients` and when sending. Before, an admin who could see any notification in the selected organization could read other organizations' notifications by id, and a user who had received one notification could read any other.
