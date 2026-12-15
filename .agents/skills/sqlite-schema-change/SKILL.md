---
name: sqlite-schema-change
description: Plan and test a data-preserving SQLite migration when changing Orchideskit tables, constraints or stored values.
---

1. Read `src/Orchideskit/OrchidStore.cs` and its tests. Identify which stored facts and IDs must survive. Never open a personal database.
2. First write a test that builds the previous schema in a temporary file with synthetic rows, including two plants with the same name. The original unversioned schema has `PRAGMA user_version = 0`, just like an empty database.
3. Keep SQL in the store. `CREATE TABLE IF NOT EXISTS` does not upgrade a table. Apply ordered changes and update `user_version` together in a transaction. Reject unknown newer versions rather than overwriting them.
4. Test a fresh file, upgrade, second open and a write after upgrade. Assert old IDs and values survive. Check rollback on failure for multi-step changes. Run `./.dotnet/dotnet test` from the repository root after the local SDK setup in `AGENTS.md`.
