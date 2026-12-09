# LoanDesk

**SME loan application and approval system:** an ASP.NET Core 10 Web API with a React 19 + TypeScript front end, SQL Server through EF Core, and CI/CD to Azure with GitHub Actions.

**Live demo:** https://loandesk-demo-q7r3.azurewebsites.net (free tier: the first request after a quiet spell can take up to a minute, see [Cold starts](#cold-starts))

![Review queue](docs/screenshots/03-review-queue.png)

---

## The problem

A small Malaysian bank handles SME loan applications by email, PDF forms and a shared spreadsheet. Nobody can see where an application is, missing information is chased by email, nothing stops one person from assessing **and** approving a loan, decisions are recorded without reasons, and audit cannot reconstruct who did what.

LoanDesk replaces that with one controlled, auditable workflow:

- **Applicants** register, fill in an application, upload PDF documents, submit, answer information requests and follow the status.
- **Loan Officers** work through a review queue, request information and recommend approval or rejection.
- **Approvers** make the final decision, with a mandatory reason. The person who recommended an application can take **no** approver action on it (four-eyes rule).
- **Admins** create staff accounts and manage roles.
- Every state change is written to an **append-only audit trail**, and a **dashboard** shows volumes by status and average processing times.

The business analysis is in [`docs/`](docs): [requirements](docs/requirements.md), [process flow and state machine](docs/process-flow.md), [user stories](docs/user-stories.md) and [UAT cases](docs/uat-test-cases.md).

## Screenshots

| | |
|---|---|
| ![Login](docs/screenshots/01-login-and-register.png) Login and registration | ![Draft](docs/screenshots/02-applicant-draft-with-documents.png) Applicant: draft with documents |
| ![Info requested](docs/screenshots/04-applicant-info-requested.png) Applicant: the bank asked for information | ![Approval queue](docs/screenshots/05-approval-queue.png) Approver: approval queue |
| ![Approver view](docs/screenshots/06-approver-application.png) Approver: decision screen | ![Audit trail](docs/screenshots/07-staff-audit-trail.png) Audit trail, newest first |
| ![Dashboard](docs/screenshots/08-dashboard.png) Dashboard | ![Users](docs/screenshots/09-users.png) Admin: users and roles |

The screenshots were taken on the live site during the automated UAT run.

## Demo accounts

All demo accounts share one password. It is generated at deployment, stored only in the web app's configuration, and not published here; ask me for it. All companies and people are fictional.

| Email | Role |
|---|---|
| `aminah@kedaimaju.demo` | Applicant (Kedai Maju Sdn Bhd) |
| `raj@tekniksinar.demo` | Applicant (Teknik Sinar Sdn Bhd) |
| `officer1@loandesk.demo` | Loan Officer |
| `approver1@loandesk.demo` | Approver |
| `officerapprover@loandesk.demo` | Loan Officer **and** Approver (shows the four-eyes rule) |
| `admin@loandesk.demo` | Admin |

You can also register your own applicant account on the login page.

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        SPA["React 19 + TypeScript<br/>(Vite build)"]
    end

    subgraph AppService["Azure App Service (Linux, F1)"]
        direction TB
        Static["Static files + SPA fallback<br/>(wwwroot)"]
        API["ASP.NET Core 10 Web API<br/>JWT auth, role policies,<br/>security headers"]
        App["Application layer<br/>use cases, authorization rules"]
        Dom["Domain<br/>LoanApplication state machine,<br/>four-eyes rule, audit entries"]
        Infra["Infrastructure<br/>EF Core, ASP.NET Identity,<br/>document storage"]
        Files[("/home/data/uploads<br/>PDF documents")]
    end

    SQL[("Azure SQL Database<br/>serverless, free offer")]

    subgraph GitHub
        CI["GitHub Actions<br/>build, test, migration check,<br/>deploy"]
    end

    SPA -- "HTTPS, same origin<br/>/api/* with Bearer token" --> API
    SPA -. "index.html, JS, CSS" .- Static
    API --> App --> Dom
    App --> Infra
    Infra --> SQL
    Infra --> Files
    CI -- "OIDC, no stored secret:<br/>migrate with sqlcmd, then deploy" --> AppService
    CI -- "idempotent migration script" --> SQL
```

- **Clean Architecture.** `LoanDesk.Domain` holds the rules: the status transitions T1–T8, the four-eyes rule and the audit entries, with no framework dependencies. `LoanDesk.Application` holds the use cases and who may see what. `LoanDesk.Infrastructure` holds EF Core, Identity and file storage, and `LoanDesk.Api` holds HTTP, authentication and hosting.
- **One origin.** The API serves the React build from `wwwroot`, so there is no CORS, the Content-Security-Policy can be `'self'` only, and deep links like `/review-queue` fall back to `index.html`. Unknown `/api`, `/swagger` and `/openapi` paths and missing files return a 404, never the app shell or a 401.
- **Secure by default.** Every endpoint requires a logged-in user unless it is explicitly anonymous, and a test lists every anonymous endpoint. Staff endpoints use role policies, and applicants only ever see their own applications.
- **Concurrency.** Applications carry a version number (optimistic concurrency), so two staff members acting on the same application at once get a 409 instead of a lost update.

## Run it locally

Prerequisites: .NET SDK 10.0.4xx, Node.js 24, and SQL Server (LocalDB, Express or Developer edition).

```powershell
# 1. Secrets (stored outside the repository, in .NET user-secrets)
cd src/LoanDesk.Api
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>"
dotnet user-secrets set "DemoUsers:Password" "<a password with upper, lower, digit and symbol>"

# 2. Database (connection string in appsettings.Development.json: localhost, Windows authentication)
cd ../..
dotnet tool restore
dotnet ef database update --project src/LoanDesk.Infrastructure --startup-project src/LoanDesk.Api

# 3. API on http://localhost:5148 (seeds demo users and applications in Development)
dotnet run --project src/LoanDesk.Api

# 4. Front end on http://localhost:5173 (proxies /api to the API)
cd src/loandesk-web
npm ci
npm run dev
```

**Tests:**

```powershell
dotnet test LoanDesk.slnx                 # unit + integration (integration tests use SQLite in memory, no SQL Server needed)
cd src/loandesk-web; npm test             # frontend
```

The automated UAT runner in [`tests/uat`](tests/uat) drives a real browser through all 40 UAT cases against any running site (`UAT_BASE_URL`, `UAT_DEMO_PASSWORD`).

## Tests

| Suite | Count | What it covers |
|---|---|---|
| Unit (xUnit) | 163 | Domain rules, every allowed and refused state transition, the four-eyes rule, eligibility limits, processing-time calculations |
| Integration (xUnit + `WebApplicationFactory`) | 183 | The real HTTP API: authentication, role policies, ownership checks, file upload rules, the audit trail, the dashboard, hosting (SPA fallback, 404s, security headers), and the endpoint security inventory |
| Frontend (Vitest + Testing Library) | 82 | Screens, route protection, forms and error messages |
| Automated UAT (Playwright) | 40/40 | Every UAT case, run through the live site's screens on 2026-12-09 ([results](docs/uat-test-cases.md#4-results-summary)) |

The tests were checked by **mutation**: deliberate faults, such as removing the four-eyes check, letting any approver open any decided application, or dropping the CSP header, must each make at least one test fail. See [AI_USAGE.md](AI_USAGE.md) for how this was done.

## CI/CD and Azure

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) runs on every push and pull request:

1. **Backend:** build, unit and integration tests, then publish the API.
2. **Migration script:** generates the idempotent EF Core script and runs it **twice** against a SQL Server container. That catches scripts that only work on an empty database, or only once.
3. **Frontend:** lint, tests, production build.
4. **Deploy** (pushes to `main` only, after all three pass):
   - signs in to Azure with **OpenID Connect** as a user-assigned managed identity, so no Azure secret is stored in GitHub. The identity can only manage this web app and this SQL server.
   - reads the database login from the web app's configuration and masks it in the log;
   - opens the SQL firewall for **this runner's IP only**, applies the migrations with `sqlcmd`, and removes the rule again, even if a step fails;
   - deploys the API with the React build in `wwwroot`;
   - runs a smoke test: the app shell loads, `/swagger` and `/openapi` return 404, and the API refuses requests without a token.

The database schema is migrated **before** the new code goes live. The app never migrates itself at startup.

**Azure resources** (all in one resource group, `rg-loandesk-demo`, region East Asia):

| Resource | Name | SKU |
|---|---|---|
| App Service plan | `asp-loandesk-demo` | **F1 Free**, Linux |
| Web app | `loandesk-demo-q7r3` | .NET 10, HTTPS only, TLS 1.2+, FTP and basic publishing credentials off |
| SQL server | `sql-loandesk-demo-q7r3` | TLS 1.2+, firewall allows only the web app's outbound IPs |
| SQL database | `sqldb-loandesk` | General Purpose serverless Gen5, **free offer**, auto-pause when the free limit is used up |
| Managed identity | `id-loandesk-github` | Federated credential for this repository's `main` branch |

## The $0 cost design

The demo is built to cost nothing, and a mistake should cost at most a few cents:

- **Only free SKUs.** The App Service F1 plan is free. The SQL database uses Azure's free offer of 100,000 vCore-seconds and 32 GB a month. It is set to **pause** when that is used up, instead of continuing at a charge.
- **Nothing that bills on its own.** No Application Insights, Log Analytics, Key Vault, storage account, container registry or public IP. No Always On, no App Service health check and no uptime monitor: nothing calls the site on a schedule, so the database can pause.
- **A $1 budget** on the resource group, created before any resource, with email alerts on the first actual cost and on a forecast above $1.
- **Defender for Cloud** plans that could bill App Service, SQL or Resource Manager are confirmed **Free**.
- **One resource group**, so everything is deleted with one command (see [Teardown](#teardown)).

The subscription is Azure for Students with a spending limit, so it cannot be charged to a card.

## Decisions

| Decision | Why |
|---|---|
| Clean Architecture with a rich domain model | The business rules (state machine, four-eyes rule) are the core of the product. They live in one place, without framework code, and are unit-tested exhaustively. |
| JWT bearer tokens, stored in `sessionStorage` | Simple and stateless for an SPA on the same origin. The trade-off (tokens cannot be revoked) is KL-01. |
| API and SPA on one origin | No CORS configuration, a strict CSP (`'self'` only), one deployment, one URL. |
| Append-only audit trail written by the domain | An audit entry is created in the same save as the status change, so one can never exist without the other. |
| Idempotent migration script run by CI, not migrate-on-startup | Schema changes happen once, visibly, before the new code is live. The app needs no rights to change the schema at startup, and a failed migration stops the deploy. |
| OIDC with a managed identity | No long-lived Azure secret in GitHub. The identity is limited to the two resources it deploys to. |
| Local disk for documents (`/home`) | Free, and enough for one instance. Kept behind `IDocumentStorage`, so Blob Storage is one class away (KL-05). |
| Demo data only when `DemoData:Enabled` is true | Off by default. It is on only in Development and in the Azure demo's app settings. |

The client decisions (eligibility limits in MYR, the visibility rules, the two dashboard time metrics) are recorded, with their dates, in [`docs/requirements.md`](docs/requirements.md).

## Known limitations

| ID | Limitation | Mitigation / future fix |
|---|---|---|
| KL-01 | Access tokens cannot be revoked; a JWT stays valid until it expires (60 minutes). | Short lifetime. Future: refresh tokens that can be revoked, or a deny-list. |
| KL-02 | Registration reveals whether an email is already registered. | Accepted for usability; login does not reveal it. Future: email confirmation with the same answer for new and existing emails. |
| KL-03 | Account lockout can be abused to block a real user for 15 minutes. | Time-limited. Future: rate limiting per IP, CAPTCHA, alerts. |
| KL-04 | Uploaded PDFs are not scanned for malware. | Size, extension and `%PDF-` signature are checked; downloads are always attachments with `nosniff`. Future: Defender for Storage malware scanning. |
| KL-05 | Documents are stored on the App Service's local disk. | Fine for one instance. Future: Azure Blob Storage behind the existing `IDocumentStorage` interface. |
| KL-06 | The app connects to the database as the SQL server's admin login. | Random password, stored only in the web app's configuration; the firewall admits only the web app's outbound IPs and, during a deploy, that one runner. On the free tier those outbound IPs are shared with other Azure customers, so the password is the real barrier. **Production fix:** a contained database user with least privilege (`db_datareader`, `db_datawriter`, `EXECUTE`), with the admin login kept for migrations, or Microsoft Entra authentication with the web app's managed identity, so no password exists at all. |

### Cold starts

The free tiers trade speed for cost:

- The **F1 web app** is unloaded after about 20 minutes without requests. The next request starts .NET again, which takes roughly 10–30 seconds.
- The **serverless database** pauses after an hour without connections. The first query then waits while it resumes, which can take up to about a minute. EF Core's retry-on-failure covers the "database is resuming" errors (40613), so the user sees a slow first page, not an error.
- F1 also has a daily CPU quota (60 CPU-minutes), so the demo is not suitable for load testing.

## Teardown

Everything for the demo is in one resource group. To remove all of it for good (from Azure Cloud Shell or any signed-in Azure CLI):

```bash
# 1. All Azure resources: web app, plan, SQL server and database, managed identity (and its federated credential)
az group delete -n rg-loandesk-demo --yes

# 2. The $1 budget (it sits on the subscription, outside the group)
az rest --method delete --url "https://management.azure.com/subscriptions/<subscription-id>/providers/Microsoft.Consumption/budgets/loandesk-demo-budget?api-version=2023-05-01"

# 3. The GitHub variables that point at Azure (the deploy job is skipped without them)
gh variable delete AZURE_CLIENT_ID;  gh variable delete AZURE_TENANT_ID;   gh variable delete AZURE_SUBSCRIPTION_ID
gh variable delete AZURE_RESOURCE_GROUP; gh variable delete AZURE_WEBAPP_NAME; gh variable delete AZURE_SQL_SERVER

# 4. Check: should print "false", and the budget GET should return 404 (ResourceNotFound)
az group exists -n rg-loandesk-demo
az rest --method get --url "https://management.azure.com/subscriptions/<subscription-id>/providers/Microsoft.Consumption/budgets/loandesk-demo-budget?api-version=2023-05-01"
```

## More

- [DEBUGGING.md](DEBUGGING.md): the real bugs found while building this, each with symptom, root cause, fix and regression test.
- [AI_USAGE.md](AI_USAGE.md): how an AI coding assistant was used, and how its output was verified.
