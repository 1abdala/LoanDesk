# How AI was used in LoanDesk

LoanDesk was built with the help of **an AI coding assistant**. This document says what it was used for, what I decided myself, and how I checked its output. "Generated" never meant "accepted": every step was reviewed, run and tested before it was committed. The examples below are real cases from this project, including the ones where the assistant was wrong.

## 1. How the work was organised

- **Small steps with approval gates.** The work followed a fixed order: business analysis, solution skeleton, domain, persistence, authentication, applicant flow, officer flow, approver flow, demo data, audit trail, dashboard, React frontend, CI, Azure, documentation and UAT. After each step the assistant explained what it had built and how to run and check it, and it suggested a commit message. I reviewed the step and committed it myself before the next one started. For the final deployment phase I let it commit and push directly, under a check that blocks any staged change or message containing attribution text.
- **I made the decisions.** Scope, business rules and trade-offs were mine. Some examples:
  - the eligibility limits in MYR;
  - that the person who recommended an application can take **no** approver action on it (A-04, extended after a review);
  - that a deciding approver keeps read-only access to their own decisions (FR-30);
  - the two processing-time metrics on the dashboard;
  - a $0 Azure design with a budget alert.

  The assistant proposed options and explained their consequences; the client-facing documents record each decision with its date.
- **I must be able to explain every line.** For each step the assistant also explained the concepts behind it, for example optimistic concurrency, the state machine, OIDC, idempotent migrations and the Content-Security-Policy. I asked for changes where I could not follow or did not agree.

## 2. Business analysis documents (`docs/`)

The assistant drafted the requirements specification, process flows (state machine T1–T8), user stories with acceptance criteria and the UAT cases from my description of the problem. I reviewed them as the client would. The drafts were changed whenever a decision changed. For example, the UAT expected results for the dashboard (UAT-35) were recalculated from the seeded data. UAT-30 and UAT-31 were rewritten when the approver visibility rule changed.

Each document has a version history in its header, so the changes are traceable.

## 3. Code

The assistant wrote most of the code: backend, frontend, tests and CI. It worked from the documents, so every feature traces back to a requirement or a user story, and the tests are named after them (for example `ApproverDecisionTests`, UAT-29).

## 4. How the output was verified

### Tests, and checking that the tests can fail
- **Automated tests:** 163 unit tests (domain rules, state machine, processing times), 183 integration tests (through the real HTTP API with `WebApplicationFactory`), and 82 frontend tests (Vitest and Testing Library).
- **Mutation checks.** A test that passes is only useful if it would fail when the code is wrong. After each feature I introduced deliberate faults into the code and confirmed that at least one test failed for each. Some examples:
  - removing the four-eyes check;
  - letting any approver open any decided application;
  - removing the CSP header;
  - serving the React app before authentication was decided;
  - ignoring the `DemoData:Enabled` switch.

  When a fault was **not** detected, it was either a gap that got a new test, or explained as an equivalent mutant. One example of the latter: the SQL `WHERE Status <> Draft` in the dashboard cannot be detected, because drafts have no processing times anyway.
- **The mutation process itself had a bug.** Faults were reverted by restoring backup files. The restored files kept their old timestamps, so MSBuild sometimes did not rebuild them, and a run could report the result of the *previous* mutant. The results looked suspicious (identical counts for different faults). The fix was to touch each file after restoring it so every run rebuilt.
- **A test that could not fail.** In the automated UAT run, the dashboard check (UAT-34) first "passed" while comparing an empty list: it had read the page before the data arrived. I spotted it because the recorded actual result was empty ("Counts match the queue for every status: ."). The check now waits for all six statuses before it compares.

### Reading generated code, not only running it
- **Generated migrations (BUG-001).** The first EF Core migration made `SupportingDocuments.LoanApplicationId` **nullable**, which would have allowed orphaned documents. It was found by reading the migration before it was applied to any database. The relationship is now explicitly required, and a test checks it.
- **Dependency versions.** NuGet resolved `Microsoft.Extensions.Options*` to **11.0.0**, a .NET 11 package, although the project targets .NET 10 LTS. It was pinned to 10.0.15 with the other framework packages in `Directory.Packages.props`, and `global.json` keeps the SDK on 10.0.x.
- **Enums as text in JSON.** ASP.NET Core sends enums as numbers by default (`"status": 4`). That is unreadable for API clients and breaks silently if the enum order ever changes. They are configured as text (`"PendingApproval"`), and a test checks it.
- **A secret that would not have been masked.** The first version of the deployment step that reads the database password wrote GitHub's `::add-mask::` command into the job's environment file instead of the log. The mask would never have been applied, so the password could have appeared in a later log line. I caught it in review, before the workflow ever ran; the command now goes to standard output first. A local simulation with a fake value confirmed the environment file contains only the three expected lines.

### Rehearsing before it counts
- **The deployment migration script (BUG-004).** Every migration worked with `dotnet ef database update`, but the idempotent script that the deployment runs failed on SQL Server. There were two causes:
  - `sqlcmd` needs `-I` for filtered indexes;
  - hand-written backfill SQL referred to columns that the same batch adds.

  Both were found by rehearsing the exact deployment path against a scratch database before CI existed, and fixed. The backfilled values were compared with the values the domain records.
- **A CI job that had been failing unnoticed (BUG-005).** After the first CI push, the run was reported to me as green. When the deployment was prepared, the run history showed that the migration job had failed on every run; only the other two jobs had passed. The cause was a missing `dotnet restore` that a developer machine hides. It was reproduced in a fresh `git clone` and fixed. Lesson: check every job, and rehearse from a clean clone.
- **Local rehearsal of the live site (BUG-006).** Before anything was deployed, the API was published in Release with the React build in `wwwroot`. It ran as Production against a fresh database built with the deployment script. This found that missing files returned 401 instead of 404, and while fixing it that real files stopped being served because of middleware order. Both are covered by tests now.

### Deploying to Azure
- **The Azure setup ran in Azure Cloud Shell, as me.** The university's sign-in policy blocks the Azure CLI on my own PC, and Azure requires MFA for any change. So the assistant wrote one PowerShell script, and I read it and ran it in Cloud Shell. It creates the $1 budget first, then each resource, and reads every resource back and stops if anything is not the planned free SKU. The secrets were generated inside that script and went straight into the web app's configuration. Only the demo password was printed, once, because the UAT run needs it.
- **The script needed ten runs to finish cleanly.** Each failed run stopped before anything billable was left behind, and each later run resumed where the last one stopped:
  - Cloud Shell's Azure CLI (2.91) lists runtimes and returns some properties in a different shape from the version on my PC, so two checks misread correct values.
  - Malaysia West, the preferred region, refused the free database ("not supported for … region"), so the documented fallback, East Asia, was used.
  - One **real script bug** is worth recording. PowerShell variable names are not case-sensitive, so storing the database read-back in `$db` silently overwrote `$Db`, the database name. As a result, the web app's connection string contained garbage, and the final "only planned resources" check did not recognise the database and **deleted it**. The database was empty and on the free offer, so nothing was lost or charged. The script was fixed, and the final check was changed to **stop and report** anything unexpected instead of deleting it. The database was then recreated on the free offer.
- **The first deploy failed at the Azure sign-in (BUG-008).** GitHub now sends the repository's numeric IDs in the OIDC subject. The sign-in log showed the real subject, and the federated credential was updated to match.
- **The first deploy also exposed a flaky test (BUG-007).** One frontend test mocked every request with the same response. It was fixed by faking each expected call, not by pressing "re-run" until it went green.
- **The live site was checked directly**, not only through the deploy job's smoke test:
  - HTTP redirects to HTTPS, and TLS 1.1 is refused;
  - all security headers, including HSTS, are present;
  - `/swagger`, `/openapi`, unknown `/api` paths and missing files return 404;
  - every demo account can log in with the right roles, and a wrong password gets a 401;
  - SQL Server refuses a connection from my PC with "Client with IP address … is not allowed".

### UAT
- All 40 UAT cases were run by an **automated browser script** (`tests/uat`, Playwright with Microsoft Edge) against the live Azure site with fresh seed data, on 2026-12-09: 40 passed, 0 failed. The results are recorded in `docs/uat-test-cases.md` and **labelled as an automated run**, and the raw results are in `docs/uat-runs/`.
- Before that, the same script had run 40/40 against a local rehearsal of the live site. Rehearsal and live run both recorded what was actually on the screen, not only pass/fail.
- The script follows the documented steps through the real screens and records what it actually saw for each case, so a reviewer can compare line by line. It is not a substitute for the client's own acceptance; the sign-off table is for a human tester.
- Where the script had to deviate from the written steps, the result says so:
  - UAT-29 calls the API directly, because Swagger is switched off in Production;
  - UAT-04's optional 15-minute wait was not run.

### What the assistant got wrong (and how it was caught)
Besides the cases above:

| Mistake | How it was caught |
|---|---|
| A test expected the four-eyes message in the problem's `detail`, while the API puts it in `title` | The test failed |
| After login, the app went to the start page instead of the page the user had asked for (two competing redirects) | Manual check, then a test |
| Two files whose names differ only in case (`detailsForm.ts` / `DetailsForm.tsx`) | A build error on a case-insensitive file system |
| SQL Server error 8124 in a data migration (BUG-003) | Applying the migration locally |
| `/trailing.` assumed to be a file path in a test | The test failed; ASP.NET's rule was checked and the assumption corrected |
| A PowerShell variable named `$isLinux`, which is a read-only automatic variable in PowerShell 7 | The Cloud Shell run stopped. The script was then scanned for any other built-in variable names |
| `$db` / `$Db` treated as two variables in the setup script (see "Deploying to Azure") | The final resource check deleted the database. That check now never deletes |
| Assuming the documented OIDC subject format | The first deploy's sign-in failed (BUG-008) |

## 5. What was not delegated

- Decisions about scope, rules and trade-offs.
- Accepting a step, which meant reading it, running it and committing it.
- Spending: the zero-cost rules for Azure, the budget, and the choice of the free tiers.
- Signing in to Azure and GitHub. The assistant never handled my credentials. Every change in Azure was made by me, in Cloud Shell, after reading the script. The generated secrets (JWT key, SQL password) were created inside that script and stored only in the web app's configuration. The demo password was given to the assistant only to run the UAT.
- The client sign-off of the UAT.
