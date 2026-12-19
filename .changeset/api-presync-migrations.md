---
'@eventuras/api': minor
---

The API image now ships the migration runner (`/app/migrations`), and the Helm chart can run it as an Argo CD PreSync Job (`migrations.enabled`, off by default). `apply` brings the schema up to date before the API rolls; `check` (`--check`) changes nothing and fails the deploy while migrations are pending, for databases migrated by hand.
