# Debugging Log

Real bugs found while building LoanDesk. Each entry records the symptom, how it was investigated, the root cause, the fix, and the regression test that stops it coming back.

| ID | Title | Found in | Status |
|----|-------|----------|--------|
| BUG-001 | Supporting documents could exist without an application | EF Core migration review | Fixed |
| BUG-002 | Deleting a document failed with 500 when the upload folder did not exist | Storage unit test | Fixed |
| BUG-003 | Data migration for processing times failed on SQL Server (error 8124) | Applying the migration locally | Fixed |
| BUG-004 | The idempotent migration script (used for deployment) failed on SQL Server | Rehearsing the CI migration check | Fixed |
| BUG-005 | The CI migration job failed on a fresh checkout (NETSDK1004) | First CI runs on GitHub | Fixed |
| BUG-006 | A missing file under the site returned 401 instead of 404 | Local Production rehearsal | Fixed |
| BUG-007 | A frontend login test failed at random in CI | Re-running CI for the first deployment | Fixed |
| BUG-008 | The first deployment could not sign in to Azure (AADSTS700213) | First run of the deploy job | Fixed |

---

## BUG-001 – Supporting documents could exist without an application

**Found:** 2026-12-07, while reviewing the generated `InitialCreate` migration, before it was applied to any database.

**Symptom**
The generated migration created the `SupportingDocuments.LoanApplicationId` column as **nullable**:

```csharp
LoanApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
```

`AuditEntries.LoanApplicationId` was correctly `nullable: false`. A nullable foreign key means the database would accept a document row that belongs to no loan application. That would be an orphaned file record with no owner, which matters for both data integrity and access control.

**Investigation**
- Compared the two child tables in the migration. The only difference in configuration was that `AuditEntryConfiguration` declared the foreign key explicitly as `builder.Property<Guid>("LoanApplicationId")`, while `SupportingDocument` relied on `HasForeignKey("LoanApplicationId")` alone.
- The foreign key is a *shadow property* (it has no C# property on the entity). When EF Core creates a shadow foreign key by convention, it doesn't know whether the relationship is required, so it creates it as optional, which means a nullable column.

**Root cause**
The one-to-many relationship `LoanApplication → Documents` was never marked as required, so EF Core used its convention for shadow foreign keys: optional, therefore nullable.

**Fix**
Added `.IsRequired()` to both child relationships in `LoanApplicationConfiguration`. It's also added to the audit relationship, so the rule is stated explicitly rather than relying on the type of a shadow property. Then removed the unapplied migration (`dotnet ef migrations remove`) and generated it again. Both columns are now `nullable: false`.

**Regression test**
`ModelAndMigrationTests.Child_rows_require_a_parent_application` (in `tests/LoanDesk.IntegrationTests/Persistence`) checks that the foreign key of both `SupportingDocument` and `AuditEntry` is required. `Migrations_are_up_to_date_with_the_model` also fails if the configuration changes without a new migration. Removing `.IsRequired()` was confirmed to make both tests fail.

**Lesson**
Read generated code, including migrations, before applying it. Columns that are nullable when they shouldn't be are easy to miss and expensive to fix once data exists.

---

## BUG-002 – Deleting a document failed with 500 when the upload folder did not exist

**Found:** 2026-12-07, by the new test `LocalDiskDocumentStorageTests.Deleting_a_missing_file_is_not_an_error`, written in the same step as the storage code.

**Symptom**
The test expected `DeleteAsync` to do nothing for a file that does not exist. Instead it threw:

```
System.IO.DirectoryNotFoundException : Could not find a part of the path
'...\loandesk-storage-tests\d1aab776...\40ace27c....pdf'.
   at System.IO.FileSystem.DeleteFile(String fullPath)
   at LoanDesk.Infrastructure.Storage.LocalDiskDocumentStorage.DeleteAsync(...)
```

**Investigation**
- The test's storage folder had never been created, because no file had been saved yet.
- The code assumed (and its comment said) that `File.Delete` ignores missing files. Per the .NET documentation that is only half true: a missing **file** is ignored, but a missing **directory** in the path throws `DirectoryNotFoundException`.
- Impact in the real flow: `DeleteDocumentAsync` saves the database change **first** and deletes the file **afterwards**. On a fresh server, or after the upload folder was lost (for example a new Azure instance without persistent storage), the database delete would succeed and the request would still end in a 500 error. The user would see an error for an action that had in fact worked. The compensating delete after a failed upload could hit the same exception and hide the original database error.

**Root cause**
The code relied on a wrong assumption about `File.Delete`'s behaviour, and nothing tested the "folder does not exist" case.

**Fix**
`DeleteAsync` now checks `File.Exists(path)` before deleting. `File.Exists` returns false for a missing folder too, so "already gone" is treated as success in both cases. The misleading comment is corrected and points to this entry.

**Regression test**
`Deleting_when_the_storage_folder_does_not_exist_is_not_an_error` asserts that the folder does not exist and that `DeleteAsync` completes. The original test now creates the folder first, so the two cases (missing file, missing folder) are tested separately.

**Lesson**
Write a test for every assumption in a comment, especially "this cannot fail". Edge cases at the file-system boundary (missing folders, permissions, existing files) are where code that looks correct fails in production.

---

## BUG-003 – Data migration for processing times failed on SQL Server (error 8124)

**Found:** 2026-12-08, when running `dotnet ef database update` for the new `AddProcessingTimes` migration on the local SQL Server database, before the migration was committed.

**Symptom**
The migration adds three columns (`DecidedAtUtc`, `TotalProcessingDays`, `BankProcessingDays`) and then runs a hand-written `UPDATE` that fills them for applications decided earlier. The update failed:

```
Applying migration '20261208002538_AddProcessingTimes'.
Error Number:8124,State:1,Class:16
```

SQL Server error 8124 is *"Multiple columns are specified in an aggregated expression containing an outer reference."* A follow-up query for the new columns then failed with `Invalid column name 'TotalProcessingDays'`, even though the `ALTER TABLE ... ADD` statements come before the failing `UPDATE` in the same migration.

**Investigation**
- The time spent in Info Requested was calculated inside an `OUTER APPLY` as
  `SUM(± DATEDIFF_BIG(SECOND, la.SubmittedAtUtc, ae.OccurredAtUtc))`.
  `la.SubmittedAtUtc` belongs to the outer query (the application) and `ae.OccurredAtUtc` to the inner query (its audit entries). SQL Server does not allow an aggregate inside a subquery to mix an outer column with inner columns, so the statement was rejected.
- The missing columns showed that the **whole migration had been rolled back**, not only the failing statement. EF Core runs each migration inside a database transaction on SQL Server: the three `ADD COLUMN` statements, the `UPDATE` and the insert into `__EFMigrationsHistory` either all succeed or none do. The database was left exactly as before, the migration was still listed as pending, and it could simply be run again after the fix. Without the transaction, the database would have had the new columns but no history row; the next `database update` would then fail on "column already exists", and the columns would have to be dropped by hand.
- The automated tests did not catch this. They build the schema from the model (`EnsureCreated`) on SQLite and never run the SQL Server-specific data migration.

**Root cause**
The backfill SQL used an outer-query column inside an aggregate together with inner-query columns, which SQL Server forbids (error 8124).

**Fix**
Each period in Info Requested is a pair (entry *into* Info Requested, entry *out of* it), and a decided application has no open period. So the total waiting time is Σ(ends) − Σ(starts), and the point the times are measured from cancels out. The aggregate now measures from a fixed date, `DATEDIFF_BIG(SECOND, '2000-01-01', ae.OccurredAtUtc)`, and no longer refers to the outer query. After the fix the migration applied cleanly. The backfilled values for the four seeded decided applications (5/2, 4/4, 6/6 and 9/6 days, averages 6.0 and 4.5) were checked against the values the domain calculates for the same history.

**Regression test**
None in the test suite: the integration tests run on SQLite and cannot execute SQL Server-specific SQL. Every migration is applied to the local SQL Server database and its result checked by query before it is committed. Since BUG-004, the CI job "Migration script - runs on SQL Server" (`.github/workflows/ci.yml`) also runs the deployment script against SQL Server in a container on every push, which catches this class of error automatically.

**Lesson**
Hand-written SQL in a migration is code that the normal test suite never runs, so it needs its own check against the real database engine. The migration transaction turned what could have been a half-migrated database into a simple "fix and run again".

---

## BUG-004 – The idempotent migration script (used for deployment) failed on SQL Server

**Found:** 2026-12-08, while rehearsing the planned CI check locally: the idempotent script was generated with `dotnet ef migrations script --idempotent` and run with `sqlcmd` against an empty scratch database on the local SQL Server, twice.

**Symptom**
Every migration had applied cleanly with `dotnet ef database update`, but the script failed. There were two separate errors, one behind the other:

```
Msg 1934: CREATE INDEX failed because the following SET options have incorrect settings: 'QUOTED_IDENTIFIER'.
```

and, once that was solved:

```
Msg 207, Level 16, State 1, Line 30
Invalid column name 'SubmittedAtUtc'.
```

Only the first two migrations were recorded in `__EFMigrationsHistory`; the third had been rolled back by its transaction (as in BUG-003).

**Investigation**
- *Error 1934.* The failing statements were Identity's filtered unique indexes (`UserNameIndex`, `RoleNameIndex`: `... WHERE [NormalizedUserName] IS NOT NULL`). SQL Server only creates a filtered index when `QUOTED_IDENTIFIER` is ON. EF's own connection turns it on; `sqlcmd` starts with it OFF unless it is given `-I`. This is a property of how the script is run, not a bug in the script.
- *Error 207.* The failing statement was the hand-written backfill in `AddReviewQueueAndConcurrency`: `UPDATE ... SET la.SubmittedAtUtc = ...`. The `ALTER TABLE ... ADD [SubmittedAtUtc]` comes before it in the same migration, so the order was right.
- The difference is in how the SQL is sent. `database update` sends each statement as its own command. The idempotent script wraps each statement in `IF NOT EXISTS (... __EFMigrationsHistory ...) BEGIN ... END` and puts a whole migration into **one batch** (one `GO`). SQL Server compiles a whole batch before running any of it. At compile time the column does not exist yet, and deferred name resolution only covers missing *tables*, not missing *columns* of an existing table. So the batch is rejected before the `ALTER TABLE` ever runs.
- The `AddProcessingTimes` backfill (BUG-003) has the same problem with `DecidedAtUtc` and the other new columns.
- The generated script showed that EF already avoids this for its own SQL: its seed data and filtered indexes appear as `EXEC(N'...')`.

**Root cause**
Hand-written SQL in a migration referred to columns added earlier in the same migration. That works when statements are sent one by one, but not when the whole migration is compiled as one batch, which is what the deployment script does.

**Fix**
- A small helper, `MigrationSql.SqlAfterSchemaChanges` (in `Persistence/Migrations`), sends the SQL as `EXEC(N'...')`, doubling any single quotes. `EXEC` compiles its text only when that statement runs, after the columns exist. Both backfills use it. Their SQL text is unchanged, so the migrations stay readable.
- Changing already-applied migrations is safe here: a database that has them recorded in `__EFMigrationsHistory` never runs them again, and the statements do the same work. No shared or production database exists yet.
- Every run of the script (CI now, deployment later) uses `sqlcmd -I`.

**Verification**
- Empty database: the script ran twice with exit code 0 and no errors. All 4 migrations were recorded and all 11 tables created.
- Without `-I`, the run still fails with error 1934, which confirms that switch is needed.
- Upgrade with data: a scratch database was built up to migration 2 and the 14 applications and 54 audit entries of the local database were copied in. The full script then applied migrations 3 and 4. All backfilled values matched the values the domain had recorded, except one live-approved application that differed by 0.53 seconds: the SQL counts whole seconds and the domain counts exact ticks. Both round to the same value at the one decimal shown.

**Regression test**
The CI job "Migration script - runs on SQL Server" (`.github/workflows/ci.yml`) generates the idempotent script on every push and pull request. It runs the script twice against SQL Server 2022 in a container (`sqlcmd -b -I`, so any SQL error fails the job) and checks that every migration in the code is recorded in `__EFMigrationsHistory`.

**Lesson**
The way a migration is applied is part of what has to be tested. "Works with `database update`" did not mean "works with the script that deployment will run". Rehearse the deployment path itself, with the same tool and options, before it is needed.

---

## BUG-005 – The CI migration job failed on a fresh checkout (NETSDK1004)

**Found:** 2026-12-08, while preparing the deployment. The CI run history showed that the job "Migration script - runs on SQL Server" had failed on **both** runs since it was added (commits `6f7736a` and `dd43c87`). The backend and frontend jobs had passed, so the run had been taken for green at a glance.

**Symptom**
The step "Generate the idempotent migration script" stopped before any SQL Server work:

```
error NETSDK1004: Assets file '.../src/LoanDesk.Infrastructure/obj/project.assets.json' not found.
Run a NuGet package restore to generate this file.
```

**Investigation**
- The same command had worked locally many times, including in the BUG-004 rehearsal. The difference was the state of the folder. Locally, `obj/project.assets.json` already existed from earlier builds. A CI runner starts from a fresh checkout, where no project has ever been restored.
- `dotnet ef` first asks MSBuild for the project's metadata (target framework, output paths) and only then builds. That metadata step needs restored packages, and it does not restore by itself. The backend job never hit this because it runs `dotnet restore` explicitly.
- Reproduced locally in a fresh `git clone` of the repository: `dotnet tool restore` followed by `dotnet ef migrations script` failed with exactly the same NETSDK1004 error. After `dotnet restore LoanDesk.slnx` the same command succeeded, and the script was byte-identical to the one rehearsed for BUG-004.

**Root cause**
The workflow assumed what a developer machine provides (packages already restored). The local rehearsal did not catch it because it ran in a working copy, not in a clean one.

**Fix**
The migration job now runs `dotnet restore LoanDesk.slnx` before `dotnet ef` (with a comment that points here). The new deploy job is skipped, not failed, until its Azure repository variables exist, so an unconfigured fork or a run before setup stays green for the right reason.

**Regression check**
The migration job itself: it runs on every push and pull request from a fresh checkout, so it fails again if the restore step is removed. The clean-clone reproduction above shows that this failure is real, not hypothetical.

**Lesson**
"Green" means every job, not the ones looked at. Rehearsals must start from the state that CI starts from, a fresh clone, not from a working copy that has history.

---

## BUG-006 – A missing file under the site returned 401 instead of 404

**Found:** 2026-12-08, in a local rehearsal of the Azure setup. The API was published in Release, the React build was copied into `wwwroot` exactly as the deploy job does, and it ran as Production with `DemoData:Enabled` against a fresh database built with the deployment script. Each kind of path was then requested with `curl`.

**Symptom**
`GET /assets/does-not-exist.js` returned **401 Unauthorized** (problem details), not 404. A stale browser tab that requests an asset of an older build would get an "unauthorized" answer, which points anyone debugging in the wrong direction.

**Investigation**
- File-like paths are deliberately excluded from the React fallback (`{*path:nonfile:...}`), so a missing file matched **no endpoint**.
- With no endpoint, the authorization middleware applies the application's fallback policy, "authenticated by default" (FR-04). The request had no token, so the answer was 401. The same mechanism had already been handled for `/api`, `/openapi` and `/swagger` with an anonymous 404 fallback.
- The first fix, an anonymous `{*path:file}` fallback, made the integration test `Built_files_are_served_without_a_token` fail: **real** files now returned 404. In minimal hosting, routing runs at the start of the pipeline unless `UseRouting()` is called explicitly. Routing chose the new fallback for `/assets/app.js` before the static file middleware ran, and the static file middleware does not serve a request that already has an endpoint.

**Root cause**
Requests for non-existent files reached the authorization policy because no endpoint handled them. The second problem was the order of routing relative to static files, which is implicit in minimal hosting.

**Fix**
- A third anonymous fallback, `{*path:file}`, returns 404.
- The three fallbacks cannot overlap, which matters because two matching fallbacks would make an ambiguous-match 500. The split is file versus non-file, using ASP.NET Core's own route constraints, and then the `/api|/openapi|/swagger` prefix.
- `app.UseRouting()` is now called explicitly **after** `UseStaticFiles()`, with a comment explaining why.

**Regression test**
`WebAppHostingTests`:
- `/assets/old-build.js`, `/favicon.ico` and `/api/applications/report.json` (API prefix and file-like at once) must return a 404 problem response.
- `Built_files_are_served_without_a_token` must still serve a real file. Removing `UseRouting()` makes it fail.
- `EndpointSecurityTests` lists the new anonymous endpoint explicitly.

**Lesson**
"Authenticated by default" is the right default, but every path that should not exist needs an explicit, honest answer. Middleware order is part of the behaviour: make it explicit and test it with real files.

---

## BUG-007 – A frontend login test failed at random in CI

**Found:** 2026-12-09, when the last green run on `main` (commit `9899cb2`) was re-run to start the first deployment. The same commit had passed before; on the re-run the frontend job failed, so the deploy job was skipped.

**Symptom**
`App.test.tsx > login > opens the start page for the user's role after a successful login` failed: the "Review queue" heading was never found. Vitest also reported an uncaught `TypeError: Cannot read properties of undefined (reading 'length')` in `QueueTable.tsx` (`result.items.length`).

**Investigation**
- The test mocked `fetch` with one answer for **every** request: the login response.
- After a successful login the app opens the review queue, which immediately loads `GET /api/applications/review-queue`. That request also got the login body, which has no `items`, so `QueueTable` crashed.
- Whether the assertion ran before or after that second response arrived depended on timing. That is why it passed locally and on earlier CI runs, and failed on a slower run. It could not be reproduced locally (five runs in a row passed both before and after the fix); the diagnosis comes from the CI stack trace, which points exactly at the second request.

**Root cause**
A test double that answered every call the same way. The application code was correct: the real API always returns a paged result for the queue.

**Fix**
The test now uses `fakeApi` with one route per call: `POST /api/auth/login` and `GET /api/applications/review-queue` (an empty page). Any other call would fail the test with "Unexpected API call", so an unplanned request can no longer slip through silently.

**Regression check**
Five consecutive runs of `App.test.tsx` and the full frontend suite (82 tests) pass locally, and the frontend job passed in the CI run for the fix (run `48212686260`).

**Lesson**
A catch-all mock hides the requests a screen really makes. Fake each expected call explicitly, so the test fails loudly, and deterministically, when the screen asks for something else. A test that passed once is not proof that it is stable: an unexpected red on a re-run is a bug to explain, not a reason to press "re-run" again.

---

## BUG-008 – The first deployment could not sign in to Azure (AADSTS700213)

**Found:** 2026-12-09, in the first run of the deploy job (CI run `48212686260`, after the build, test and migration jobs had passed).

**Symptom**
The step "Sign in to Azure (OIDC, user-assigned managed identity)" failed:
`AADSTS700213: No matching federated identity record found for presented assertion subject 'repo:1abdala@184470954/LoanDesk@1488008283:ref:refs/heads/main'`. Nothing was deployed.

**Investigation**
- The federated credential on the managed identity `id-loandesk-github` had been created with the documented subject `repo:1abdala/LoanDesk:ref:refs/heads/main`.
- The log of `azure/login` prints the token GitHub actually sent. Its subject contains the owner's and the repository's **numeric IDs** next to the names.
- `gh api repos/1abdala/LoanDesk/actions/oidc/customization/sub` returned `"use_immutable_subject": true`: GitHub now builds the subject claim from immutable IDs by default for this repository.

**Root cause**
The subject in Azure was written in the older, name-only format. Workload identity federation compares the subject as an exact string, so one character's difference is "no matching record".

**Fix**
The federated credential's subject was changed to the immutable form (`az identity federated-credential update ... --subject "repo:1abdala@184470954/LoanDesk@1488008283:ref:refs/heads/main"`), and the setup script now creates it with that subject. The alternative, switching the repository back to name-only subjects, was rejected: with IDs, a renamed repository, or a deleted one re-created under the same name, cannot obtain a token for this identity.

**Verification**
The re-run of the failed job signed in, migrated the database, deployed and passed its smoke test.

**Lesson**
For OIDC, read the subject from the token the platform actually sends (the login step prints it) instead of assuming the documented format. Platform defaults change.
