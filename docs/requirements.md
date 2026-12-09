# LoanDesk – Requirements Specification

| Item          | Value                                  |
|---------------|----------------------------------------|
| Document      | Requirements Specification             |
| Version       | 1.8 (KL-06: firewall as deployed) |
| Date          | 2026-12-09                             |
| Status        | Approved by client (2026-12-07)        |
| Related docs  | process-flow.md, user-stories.md, uat-test-cases.md |

---

## 1. Problem statement

A small commercial bank in Malaysia handles SME (small and medium enterprise) loan applications by email, PDF forms and a shared spreadsheet. This causes:

- **No single source of truth.** Application status lives in inboxes and spreadsheet rows, so applicants and staff cannot easily see where an application is.
- **Slow turnaround.** Applications wait in personal inboxes, and missing information is requested ad hoc by email.
- **Weak controls.** Nothing technically stops one person from both assessing and approving a loan, and decisions are often recorded without a reason.
- **No audit trail.** Internal audit and the regulator cannot reliably reconstruct who changed what, and when.
- **No management information.** Managers cannot see volumes by status or average processing time without counting by hand.

**Goal:** a web-based system in which SMEs apply for loans online and bank staff review, recommend and decide on them through a controlled, auditable workflow.

## 2. Stakeholders

| Stakeholder  | Description                                                    | Main interest |
|--------------|----------------------------------------------------------------|---------------|
| Applicant    | Owner or finance staff of an SME applying for a loan            | Simple online application, clear status, fast decision |
| Loan Officer | Bank staff who assess applications                               | One review queue, easy requests for missing info, a place to record recommendations |
| Approver     | Senior credit staff with authority to make the final decision   | Clear recommendation and evidence; decision recorded with a reason |
| Admin        | IT or operations user who manages user accounts and roles        | Control over who can do what |
| Internal Audit / Compliance (indirect) | Reviews the process after the fact         | Complete, tamper-evident history of decisions |
| Bank management (indirect) | Monitors lending operations                         | Volumes and processing times |

## 3. Scope

### 3.1 In scope
1. User registration and login for Applicants. Staff accounts (Loan Officer, Approver, Admin) are created by an Admin.
2. Role-based access to every function.
3. Applicants can create, edit, save as draft and submit a loan application.
4. Applicants can upload supporting documents (PDF only).
5. Loan Officer review queue with filters, requests for more information, and recommendations to approve or reject.
6. Final approve/reject decision by an Approver, with a mandatory reason.
7. Automatic eligibility checks against configurable rules.
8. An audit trail of every status change and decision, shown as a timeline.
9. Officer dashboard showing counts by status and average processing time.
10. Deployment to Microsoft Azure (lowest-cost tiers).

### 3.2 Out of scope
- Credit scoring, credit bureau checks (e.g. CCRIS/CTOS) and other external system integrations.
- Loan disbursement, repayment schedules, interest calculation and loan servicing.
- E-signature and generation of offer letters.
- Email/SMS notifications (status is visible in the application instead).
- Multi-language user interface (English only).
- Mobile apps (the web UI should still be usable on a phone browser).
- Applicant withdrawal of a submitted application (possible future enhancement).
- Single sign-on with the bank's corporate directory (Microsoft Entra ID) – a natural next step, but LoanDesk uses ASP.NET Core Identity.

## 4. Assumptions (recorded from client Q&A)

| ID   | Assumption | Source |
|------|------------|--------|
| A-01 | Loan amounts are in **Malaysian Ringgit (MYR)**. The allowed requested amount is **RM 20,000 – RM 1,000,000**. | Client (confirmed 2026-12-07) |
| A-02 | The company must have been trading for at least **2 years**. | Client |
| A-03 | Tenure must be between **6 and 60 months** (inclusive). | Client |
| A-04 | **Four-eyes principle:** the user who made the latest recommendation on an application cannot take any approver action on it (approve, reject or return for review), even if they hold both roles. | Client |
| A-05 | Supporting documents: **PDF only, max 5 MB per file, max 5 files per application**. | Client |
| A-06 | Eligibility thresholds (A-01 to A-03) must be configurable without code changes. | BA proposal |
| A-07 | Each company is identified by its SSM registration number (Companies Commission of Malaysia). One applicant user represents one company. | BA proposal |
| A-08 | An application can be edited only in *Draft* or *Info Requested* status. | BA proposal |
| A-09 | An application that fails the eligibility rules **cannot be submitted**. The applicant sees which rules failed. There is no officer override in this release (see section 7). | BA proposal, accepted by client |
| A-10 | After the applicant responds to an information request, the application goes back to *Submitted* and re-enters the officer queue. | BA proposal |
| A-11 | The officer's recommendation is a separate status (*Pending Approval*) so that Approvers have their own queue. | BA proposal, accepted by client – see process-flow.md |
| A-12 | Approved or Rejected is final. There is no appeal process in the system. | BA proposal |
| A-13 | Times are stored in UTC and displayed in Malaysia time (MYT, UTC+8). | BA proposal |
| A-14 | All demo data is fictional. No real company or personal data is used. | Client brief |
| A-15 | When a user requests another user's application, the API returns 404 Not Found rather than 403, so it does not reveal that the application exists. | Client (confirmed 2026-12-07) |
| A-16 | Applicants see a **filtered timeline**: status changes, the officer's info-request comment, and the final outcome. They do **not** see internal recommendation comments, decision reasons or return-for-review comments. On rejection they see the standard message: *"Your application was not approved. Please contact the bank for details."* Every step taken by bank staff is shown as **"Bank"**; staff names, emails and roles are never shown to applicants. Applicants also see **their own** comment when resubmitting. Staff see the full audit trail. | Client (confirmed 2026-12-07; "Bank" label and own comment confirmed 2026-12-08) |

## 5. Functional requirements

Priority uses MoSCoW: **M**ust, **S**hould, **C**ould, **W**on't (this release).

### 5.1 Authentication and authorisation
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-01 | Applicants can register with email and password and then log in. | M |
| FR-02 | Users log in with email and password and receive a time-limited access token (JWT). | M |
| FR-03 | The system supports four roles: Applicant, Loan Officer, Approver and Admin. | M |
| FR-04 | Every API endpoint enforces role-based authorisation. Unauthenticated requests get 401. Requests from the wrong role get 403. | M |
| FR-05 | Admins can create staff users and assign or remove roles. | S |
| FR-06 | Applicants can see only their own applications and documents. | M |

### 5.2 Loan application (Applicant)
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-10 | Applicants can create a draft application with company name, SSM registration number, date of incorporation, industry, annual revenue (MYR), requested amount (MYR), purpose and tenure (months). | M |
| FR-11 | Applicants can edit and save a draft as many times as they like. | M |
| FR-12 | Applicants can upload PDF documents within the limits in A-05. The system checks file type by content as well as by extension. | M |
| FR-13 | Applicants can delete a document while the application is editable. | S |
| FR-14 | Applicants can submit a draft. Required fields and eligibility rules are checked first, and at least one document is required. | M |
| FR-15 | Applicants can see the status and timeline of each of their applications. | M |
| FR-16 | When information is requested, the applicant sees the officer's comment, can update the application and documents, and can resubmit. | M |

### 5.3 Review (Loan Officer)
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-20 | Officers see a review queue of applications that are not drafts, filtered by status, amount range and submission date, and sorted oldest first. | M |
| FR-21 | Officers can start a review (Submitted → Under Review). | M |
| FR-22 | Officers can request more information with a mandatory comment (Under Review → Info Requested). | M |
| FR-23 | Officers can recommend approval or rejection with a mandatory comment (Under Review → Pending Approval). | M |
| FR-24 | Officers can view and download the uploaded documents. | M |

### 5.4 Decision (Approver)
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-30 | Approvers see a queue of applications in Pending Approval only (not the officer review queue). For any application in that queue they can open the full details, documents and audit timeline read-only. After approving or rejecting an application, the deciding approver keeps read-only access to it (details, documents and timeline); it no longer appears in their queue, and other approvers cannot open it. | M |
| FR-31 | Approvers can approve or reject with a mandatory reason. | M |
| FR-32 | The system blocks any approver action (approve, reject, return for review) by the same user who made the latest recommendation (A-04). | M |
| FR-33 | Approvers can return an application to the officer for further review (Pending Approval → Under Review) with a comment. | S |

### 5.5 Workflow rules
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-40 | All status transitions are defined in one place (a domain state machine). | M |
| FR-41 | An invalid transition (for example Draft → Approved) is refused with HTTP 409 Conflict and a clear message. | M |

### 5.6 Eligibility rules
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-50 | The requested amount must be within the configured minimum and maximum (A-01). | M |
| FR-51 | The company must be at least the configured minimum age (A-02), calculated from the date of incorporation to the submission date. | M |
| FR-52 | Tenure must be within the configured range (A-03). | M |
| FR-53 | Thresholds are read from configuration (appsettings.json or environment), not hard-coded. | M |
| FR-54 | The eligibility result lists every failed rule, not only the first one. | S |

### 5.7 Audit trail
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-60 | Every status change records the application, the user, the user's role, a UTC timestamp, the old status, the new status and the comment or reason. | M |
| FR-61 | Audit entries cannot be edited or deleted through the application. | M |
| FR-62 | The application page shows the audit entries as a timeline, newest first. Staff see every entry with full comments. Applicants see the filtered view described in A-16. | M |

### 5.8 Dashboard
| ID    | Requirement | Priority |
|-------|-------------|----------|
| FR-70 | Officers and Approvers see the number of applications in each status. | M |
| FR-71 | For decided applications, the dashboard shows two averages: **total time** (first submission to final decision) and **bank processing time** (the same period minus time spent in Info Requested). See process-flow.md section 4. | M |
| FR-72 | Dashboard figures are calculated with database-side aggregation. | S |

## 6. Non-functional requirements

### 6.1 Security
| ID     | Requirement |
|--------|-------------|
| NFR-01 | Passwords are hashed by ASP.NET Core Identity and never stored or logged in plain text. Minimum password length is 8, with mixed character types. After **5 consecutive failed logins** the account is **locked for 15 minutes**. During the lockout even the correct password is refused, with the same generic message. |
| NFR-02 | All traffic uses HTTPS. Access tokens expire after 60 minutes. |
| NFR-03 | No secrets (connection strings, JWT signing keys) are committed to source control. Local development uses .NET user-secrets. Azure uses App Service configuration or Azure Key Vault. |
| NFR-04 | All database access goes through EF Core with parameterised queries. No string-concatenated SQL is used. |
| NFR-05 | Uploaded files are validated by size, extension and PDF signature (`%PDF-`), stored under a generated name outside the web root, and served only to authorised users. |
| NFR-06 | Every request is validated, and errors are returned as RFC 7807 ProblemDetails without stack traces or internal details. |
| NFR-07 | Only the minimum personal data is collected, in line with the Malaysian Personal Data Protection Act 2010 (PDPA). |

### 6.2 Audit and compliance
| ID     | Requirement |
|--------|-------------|
| NFR-10 | Audit records are append-only and kept for as long as the application exists. |
| NFR-11 | Each decision can be traced to an individual named user (no shared accounts). |

### 6.3 Performance and availability
| ID     | Requirement |
|--------|-------------|
| NFR-20 | Typical API responses take under 1 second for up to 20 concurrent users and 10,000 applications. |
| NFR-21 | The review queue is paginated (default 20 per page). |
| NFR-22 | The demo environment runs on free or lowest-cost Azure tiers. Cold starts and occasional downtime are acceptable. |

### 6.4 Maintainability and quality
| ID     | Requirement |
|--------|-------------|
| NFR-30 | The solution uses a layered structure: Api, Application, Domain and Infrastructure. |
| NFR-31 | The state machine and eligibility rules have unit tests, including boundary values. Main flows and authorisation have integration tests. |
| NFR-32 | CI builds the solution and runs all tests on every push. |
| NFR-33 | The API is documented with OpenAPI/Swagger. |

### 6.5 Usability
| ID     | Requirement |
|--------|-------------|
| NFR-40 | The UI works in current Chrome, Edge and Firefox and is usable on a phone-sized screen. |
| NFR-41 | Validation messages are shown next to the field and in plain language. |

## 7. Known limitations and future enhancements

### 7.1 Known limitations (accepted for this release)

| ID | Limitation | Impact | Mitigation / future option |
|----|------------|--------|----------------------------|
| KL-01 | **Access tokens cannot be revoked.** A JWT stays valid until it expires (60 minutes). | A role change or a removed account takes effect only at the user's next login, and a stolen token can be used until it expires. | Short token lifetime (60 min, 30 s clock skew). Future: short-lived access tokens plus refresh tokens that can be revoked, or a token deny-list. |
| KL-02 | **Registration reveals whether an email is already registered** ("This email is already registered", US-01 #2). | An attacker could check whether a given email has an account. | Accepted trade-off for usability. Login does not reveal it. Future: an email-confirmation flow with the same answer for new and existing emails. |
| KL-03 | **Lockout can be abused to block a real user** by entering wrong passwords on purpose. | The affected user cannot log in for 15 minutes. | The lockout is time-limited. Future: rate limiting per IP address, CAPTCHA after repeated failures, and alerts on unusual failure rates. |
| KL-04 | **Uploaded files are not scanned for malware.** The checks confirm size, extension and that the content starts like a PDF (`%PDF-`), but not that the file is safe to open. | A malicious PDF could reach a Loan Officer's computer when downloaded. | Downloads are always sent as attachments with `nosniff`, never shown inline. Future: Microsoft Defender for Storage malware scanning, or a scanning service, before a file is made visible to staff. |
| KL-05 | **Documents are stored on the server's local disk** (`App_Data/uploads`; on Azure App Service the persistent `/home` share). | Works for a single instance. Scaling out to several instances or regions needs shared storage. Backups depend on App Service backups. | All file access goes through `IDocumentStorage`, so moving to Azure Blob Storage needs only a new Infrastructure class and configuration. The application code stays the same. |
| KL-06 | **The application connects to the database as the SQL server's admin login.** The Azure demo uses one SQL login for everything, including the deployment's migrations. | If the web app were compromised, the attacker would have full control of the database (schema changes, other databases on the server), not only the data the application needs. | The password is random, stored only in the App Service connection string, and never in the repository or GitHub; the firewall admits only the web app's possible outbound IP addresses (one single-IP rule each) and, during a deployment, that one runner's IP. On the free App Service tier those outbound addresses are shared with other Azure customers, so the firewall narrows access but the password remains the real barrier. **Production fix:** a contained database user with least privilege (`db_datareader`, `db_datawriter`, `EXECUTE` only) for the application, the admin login kept for migrations only, or better, Microsoft Entra authentication with the web app's managed identity, so no password exists at all. |

### 7.2 Future enhancements

| ID   | Item | Notes |
|------|------|-------|
| FE-01 | **Officer override of eligibility with a recorded reason** | In this release, ineligible applications are blocked at submission (A-09). A future release could let a Loan Officer accept an ineligible application by exception, for example a strong company that has been trading for 22 months. The override would record a mandatory reason in the audit trail, and the four-eyes rule would still apply to the final decision. |
| FE-02 | Applicant withdrawal of a submitted application | Listed as out of scope in 3.2. |
| FE-03 | Email notifications on status change | Listed as out of scope in 3.2. |
| FE-04 | Single sign-on with Microsoft Entra ID for staff | Listed as out of scope in 3.2. |
| FE-05 | **Separate customer-facing message on decisions** | In this release the Approver's reason is internal only, and rejected applicants see a fixed standard message (A-16). A future release could add a second, optional field for the decision, "Message to applicant", so the bank can explain a decision in customer-friendly words while keeping the internal reason private. |

## 8. Open questions for the client

| ID   | Question | Proposed answer |
|------|----------|-----------------|
| Q-01 | Is the amount range RM 20,000 – RM 1,000,000 correct? | **Resolved:** confirmed by the client (A-01) |
| Q-02 | Should there be a limit relative to annual revenue (e.g. amount ≤ 50% of revenue)? | Not in this release |
| Q-03 | How long should rejected applications and documents be kept? | Out of scope for the demo. Production would follow the bank's retention policy. |

## 9. Glossary

| Term | Meaning |
|------|---------|
| SME | Small and medium enterprise |
| SSM | Suruhanjaya Syarikat Malaysia – Companies Commission of Malaysia |
| PDPA | Personal Data Protection Act 2010 (Malaysia) |
| Four-eyes principle | A control in which two different people must be involved in a decision |
| Tenure | Loan duration in months |
| JWT | JSON Web Token – a signed token that proves who the user is and which roles they have |
