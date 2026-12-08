# LoanDesk – User Stories

| Item          | Value                                         |
|---------------|-----------------------------------------------|
| Document      | User Stories with Acceptance Criteria         |
| Version       | 1.3 (US-10 #2a: access to own decisions)      |
| Date          | 2026-12-08                                    |
| Status        | Approved by client (2026-12-07)               |
| Related docs  | requirements.md, process-flow.md (T1–T8), uat-test-cases.md |

**Format:** each story follows *As a [role], I want [goal], so that [benefit]*. Acceptance criteria use *Given / When / Then*. Priority uses MoSCoW (Must / Should / Could / Won't). The **Traces to** line links each story to requirement IDs in requirements.md and transition IDs in process-flow.md.

Fictional demo users used in the examples:

| User | Role |
|------|------|
| `aminah@kedaimaju.demo` | Applicant – Kedai Maju Sdn Bhd |
| `raj@tekniksinar.demo` | Applicant – Teknik Sinar Sdn Bhd |
| `officer1@loandesk.demo` | Loan Officer |
| `approver1@loandesk.demo` | Approver |
| `officerapprover@loandesk.demo` | Has both Loan Officer and Approver roles (used to test the four-eyes rule) |
| `admin@loandesk.demo` | Admin |

---

## Epic A – Applicant

### US-01 Register and log in
**As an** Applicant, **I want** to register with my email and a password and then log in, **so that** I can apply for a loan online without visiting a branch.
**Priority:** Must · **Traces to:** FR-01, FR-02, NFR-01, NFR-02

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** I am on the registration page, **when** I enter a new email and a valid password, **then** my account is created with the Applicant role and I can log in. |
| 2 | **Given** an account with my email already exists, **when** I try to register, **then** I see "This email is already registered" and no second account is created. |
| 3 | **Given** I enter a password shorter than 8 characters or without mixed character types, **when** I submit, **then** I see the password rules and the account is not created. |
| 4 | **Given** I enter a wrong password, **when** I log in, **then** I see "Invalid email or password", which does not reveal whether the email exists. |
| 5 | **Given** I logged in more than 60 minutes ago, **when** my token expires, **then** I am asked to log in again. |

### US-02 Create and save a draft application
**As an** Applicant, **I want** to fill in my company and loan details and save them as a draft, **so that** I can collect information over several sessions before submitting.
**Priority:** Must · **Traces to:** FR-10, FR-11, A-07, A-08

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** I am logged in as an Applicant, **when** I create a new application, **then** it is saved with status **Draft** and its timeline shows "Created". |
| 2 | **Given** a Draft application, **when** I change the requested amount and click Save, **then** the new value is stored and the status stays Draft. |
| 3 | **Given** I leave optional fields empty, **when** I save, **then** the draft is still saved. Required-field checks happen only at submission. |
| 4 | **Given** I enter an invalid value (e.g. negative amount, text in the SSM number field), **when** I save, **then** I see the error next to the field and the invalid value is not saved. |
| 5 | **Given** my application is in Submitted, Under Review, Pending Approval, Approved or Rejected, **when** I try to edit it, **then** editing is not possible (the UI hides the edit option and the API returns 409). |

### US-03 Upload supporting documents
**As an** Applicant, **I want** to upload PDF documents such as financial statements and my SSM certificate, **so that** the bank has the evidence it needs to assess my application.
**Priority:** Must · **Traces to:** FR-12, FR-13, NFR-05, A-05

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** a Draft application, **when** I upload a valid 2 MB PDF, **then** it appears in the document list with its original name, size and upload date. |
| 2 | **Given** a file of exactly 5 MB, **when** I upload it, **then** it is accepted. **Given** a file larger than 5 MB, **then** it is rejected with "Maximum file size is 5 MB". |
| 3 | **Given** a `.docx` file, or a file renamed to `.pdf` that is not really a PDF, **when** I upload it, **then** it is rejected with "Only PDF files are allowed". |
| 4 | **Given** the application already has 5 documents, **when** I upload a 6th, **then** it is rejected with "Maximum 5 documents per application". |
| 5 | **Given** a Draft or Info Requested application, **when** I delete a document, **then** it is removed from the list. |
| 6 | **Given** another applicant knows the document's URL, **when** they request it, **then** they receive 404 (A-15). |

### US-04 Submit an application with eligibility check
**As an** Applicant, **I want** the system to check my application against the bank's eligibility rules when I submit, **so that** I know immediately if I qualify instead of waiting days for a rejection.
**Priority:** Must · **Traces to:** FR-14, FR-50 – FR-54, A-01 – A-03, A-09, T1

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** a complete Draft with at least one PDF that meets all rules, **when** I click Submit, **then** the status becomes **Submitted** and the timeline shows the submission. |
| 2 | **Given** the requested amount is **RM 20,000.00** or **RM 1,000,000.00**, **when** I submit, **then** the amount rule passes (boundaries are inclusive). |
| 3 | **Given** the requested amount is **RM 19,999.99** or **RM 1,000,000.01**, **when** I submit, **then** submission is refused with "Requested amount must be between RM 20,000 and RM 1,000,000". |
| 4 | **Given** a tenure of **6** or **60** months, **then** the tenure rule passes. **Given** **5** or **61** months, **then** submission is refused. |
| 5 | **Given** the company was incorporated **exactly 2 years** before today, **then** the age rule passes. **Given** it was incorporated 2 years minus 1 day before today, **then** submission is refused with "Company must have been trading for at least 2 years". |
| 6 | **Given** the application fails several rules, **when** I submit, **then** I see **every** failed rule at once and the status stays Draft. |
| 7 | **Given** the application has no documents, **when** I submit, **then** submission is refused with "At least one supporting document is required". |
| 8 | **Given** the bank changes the minimum amount in configuration, **when** the API restarts, **then** the new threshold is used without a code change (FR-53). |

### US-05 Track my application's status and history
**As an** Applicant, **I want** to see a list of my applications with their current status and a timeline of what happened, **so that** I don't need to email or phone the bank to ask for updates.
**Priority:** Must · **Traces to:** FR-06, FR-15, FR-62, A-13, A-15, A-16

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** I have three applications, **when** I open "My applications", **then** I see all three with company name, amount, status and last updated date, and I do not see anyone else's. |
| 2 | **Given** I open one application, **when** the page loads, **then** I see a timeline, newest first, with date and time (MYT), the action, the new status and any comment addressed to me. |
| 3 | **Given** I change the URL to another applicant's application ID, **when** the page loads, **then** I see "Application not found" (API returns 404). |
| 4 | **Given** my application has been through review, **when** I view its timeline, **then** I see each status change and the officer's info-request comment, but **not** the officer's recommendation comment, the approver's reason or return-for-review comments (A-16). Steps taken by staff are shown as "Bank", without names, and my own resubmission comment is shown. |
| 5 | **Given** my application was **Rejected**, **when** I open it, **then** I see "Your application was not approved. Please contact the bank for details." and not the internal reason. |

### US-06 Respond to a request for more information
**As an** Applicant, **I want** to see what the officer needs, update my application and resubmit, **so that** my application can continue without starting again.
**Priority:** Must · **Traces to:** FR-16, A-08, A-10, T4

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** my application is **Info Requested**, **when** I open it, **then** the officer's comment is shown prominently at the top. |
| 2 | **Given** it is Info Requested, **when** I edit the details or upload an extra PDF and click Resubmit, **then** the status becomes **Submitted** and it returns to the officer queue. |
| 3 | **Given** my changes now break an eligibility rule, **when** I resubmit, **then** resubmission is refused with the failed rules and the status stays Info Requested. |

---

## Epic B – Loan Officer

### US-07 Review queue with filters
**As a** Loan Officer, **I want** a queue of submitted applications that I can filter and sort, **so that** I work on the oldest and most relevant applications first.
**Priority:** Must · **Traces to:** FR-20, FR-21, FR-24, NFR-21, T2

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** applications exist in several statuses, **when** I open the queue, **then** I see non-Draft applications sorted by submission date, oldest first, 20 per page. Drafts are never shown. |
| 2 | **Given** I filter by status "Submitted" and amount RM 50,000 – RM 200,000, **when** I apply the filter, **then** only matching applications are shown. |
| 3 | **Given** a **Submitted** application, **when** I click Start review, **then** the status becomes **Under Review** with my name in the timeline. |
| 4 | **Given** an application under review, **when** I click a document, **then** the PDF downloads. |
| 5 | **Given** I am logged in as an Applicant, **when** I call the queue endpoint directly, **then** I receive 403. |

### US-08 Request more information
**As a** Loan Officer, **I want** to send an application back to the applicant with a comment explaining what is missing, **so that** I don't have to chase them by email.
**Priority:** Must · **Traces to:** FR-22, T3

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** an **Under Review** application, **when** I enter "Please upload 2025 audited accounts" and click Request info, **then** the status becomes **Info Requested** and the comment appears in the timeline. |
| 2 | **Given** I leave the comment empty, **when** I click Request info, **then** I see "A comment is required" and the status does not change (API returns 400). |
| 3 | **Given** a **Submitted** application that has not been picked up yet, **when** I try to request info, **then** the action is refused (409) because review has not started. |

### US-09 Recommend approval or rejection
**As a** Loan Officer, **I want** to record my recommendation and reasoning, **so that** the Approver can decide based on my assessment.
**Priority:** Must · **Traces to:** FR-23, T5

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** an **Under Review** application, **when** I choose "Recommend approve" with a comment and confirm, **then** the status becomes **Pending Approval** and the timeline records my recommendation and comment. |
| 2 | **Given** I don't choose Approve or Reject, or leave the comment empty, **when** I confirm, **then** I see a validation error (400) and the status does not change. |
| 3 | **Given** an application that is already **Pending Approval**, **when** I try to recommend again, **then** I receive 409. |

---

## Epic C – Approver

### US-10 Make the final decision
**As an** Approver, **I want** to approve or reject recommended applications with a recorded reason, **so that** every lending decision is justified and traceable.
**Priority:** Must · **Traces to:** FR-30, FR-31, FR-32, A-04, A-12, T6, T7

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** I am logged in as an Approver, **when** I open my queue, **then** I see only **Pending Approval** applications, each showing the officer's recommendation. I do not see the officers' review queue. |
| 1a | **Given** an application in my queue, **when** I open it, **then** I see the full application details, the documents and the complete audit timeline **read-only**: there are no edit controls, and only the decision actions (Approve, Reject, Return for review) are available. |
| 2 | **Given** a Pending Approval application recommended by `officer1`, **when** I approve it with a reason, **then** the status becomes **Approved** and the timeline records my name and reason. |
| 2a | **Given** I approved or rejected an application, **when** I open it again, **then** I see its details, documents and timeline read-only with no actions, and it is no longer in my queue. Another approver who did not decide it cannot open it (404). |
| 3 | **Given** the same, **when** I reject with a reason, **then** the status becomes **Rejected**. |
| 4 | **Given** I leave the reason empty, **when** I approve or reject, **then** I see "A reason is required" (400) and the status does not change. |
| 5 | **Given** `officerapprover` recommended this application, **when** `officerapprover` tries to approve or reject it, **then** the action is refused (409) with "The user who recommended an application cannot make the final decision". |
| 6 | **Given** an application that is already **Approved** or **Rejected**, **when** anyone tries any further action, **then** they receive 409. |
| 7 | **Given** I am logged in as a Loan Officer only, **when** I call the approve endpoint, **then** I receive 403. |

### US-11 Return an application for further review
**As an** Approver, **I want** to send an application back to the Loan Officer with a comment, **so that** questions about the assessment are resolved before I decide.
**Priority:** Should · **Traces to:** FR-33, FR-32, A-04, T8

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** a **Pending Approval** application, **when** I click Return for review with the comment "Please verify collateral valuation", **then** the status becomes **Under Review** and it reappears in the officer queue. |
| 2 | **Given** I leave the comment empty, **then** the action is refused (400). |
| 3 | **Given** the officer recommends again after the return, **when** I make the final decision, **then** the four-eyes check is against the **latest** recommender. |
| 4 | **Given** `officerapprover` recommended this application, **when** `officerapprover` tries to return it for review, **then** the action is refused (409) with "The user who recommended an application cannot return it for review", and the Return for review button is not shown to them. |

---

## Epic D – Oversight and administration

### US-12 View the complete audit trail
**As an** Approver (and on behalf of Internal Audit), **I want** to see every status change for an application with who, when, from-status, to-status and reason, **so that** any decision can be reconstructed and defended in an audit.
**Priority:** Must · **Traces to:** FR-60, FR-61, FR-62, NFR-10, NFR-11

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** an application that went Draft → Submitted → Under Review → Info Requested → Submitted → Under Review → Pending Approval → Approved, **when** I open its timeline, **then** I see 8 entries (creation plus 7 transitions), each showing user, role, MYT time, from-status, to-status and comment. |
| 2 | **Given** any user, including an Admin, **when** they try to edit or delete an audit entry, **then** no API endpoint exists for it. |
| 3 | **Given** a transition fails (e.g. 409), **then** no audit entry is written. |

### US-13 Officer dashboard
**As a** Loan Officer or Approver, **I want** a dashboard with counts by status and average processing times, **so that** I can spot backlogs and report performance to management.
**Priority:** Must · **Traces to:** FR-70, FR-71, FR-72, process-flow.md section 4

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** the seed data, **when** I open the dashboard, **then** I see the number of applications in each status, and the counts add up to the total excluding Drafts. |
| 2 | **Given** an application submitted 1 Dec 09:00, Info Requested 2 Dec 09:00, resubmitted 5 Dec 09:00 and approved 6 Dec 09:00, **when** it is the only decided application, **then** average total time shows **5.0 days** and average bank processing time shows **2.0 days**. |
| 3 | **Given** no application has been decided yet, **then** both averages show "–" rather than 0 or an error. |
| 4 | **Given** I am an Applicant, **when** I call the dashboard endpoint, **then** I receive 403. |

### US-14 Manage staff users and roles
**As an** Admin, **I want** to create staff accounts and assign roles, **so that** only authorised bank staff can review and decide on loans.
**Priority:** Should · **Traces to:** FR-03, FR-05, NFR-11

| # | Acceptance criteria |
|---|---------------------|
| 1 | **Given** I am an Admin, **when** I create `officer2@loandesk.demo` with the Loan Officer role, **then** that user can log in and see the review queue. |
| 2 | **Given** I remove the Approver role from a user, **when** that user next logs in and calls the approve endpoint, **then** they receive 403. |
| 3 | **Given** I am a Loan Officer, **when** I call any admin endpoint, **then** I receive 403. |

---

## Won't have (this release)

| ID | Story | Reason |
|----|-------|--------|
| US-W1 | As a Loan Officer, I want to override a failed eligibility rule with a recorded reason, so that strong borderline cases can proceed. | Future enhancement FE-01 |
| US-W2 | As an Applicant, I want to receive an email when my status changes. | Out of scope (FE-03) |
| US-W3 | As an Applicant, I want to withdraw a submitted application. | Out of scope (FE-02) |

---

## Traceability matrix

| Story | Priority | Requirements | Transitions | UAT cases |
|-------|----------|--------------|-------------|-----------|
| US-01 | Must   | FR-01, FR-02, NFR-01, NFR-02 | – | UAT-01 – 04 |
| US-02 | Must   | FR-10, FR-11, FR-41 | – | UAT-05 – 07 |
| US-03 | Must   | FR-12, FR-13, NFR-05 | – | UAT-08 – 10 |
| US-04 | Must   | FR-14, FR-50 – FR-54 | T1 | UAT-11 – 17 |
| US-05 | Must   | FR-06, FR-15, FR-62 | – | UAT-18, 19, 40 |
| US-06 | Must   | FR-16 | T4 | UAT-25 |
| US-07 | Must   | FR-04, FR-20, FR-21, FR-24 | T2 | UAT-20 – 22, 38 |
| US-08 | Must   | FR-22, FR-41 | T3 | UAT-23, 24 |
| US-09 | Must   | FR-23 | T5 | UAT-26 |
| US-10 | Must   | FR-04, FR-30 – FR-32, FR-40, FR-41 | T6, T7 | UAT-27, 29 – 31, 39 |
| US-11 | Should | FR-33 | T8 | UAT-28 |
| US-12 | Must   | FR-60 – FR-62 | all | UAT-32, 33 |
| US-13 | Must   | FR-04, FR-70 – FR-72 | – | UAT-34, 35, 38 |
| US-14 | Should | FR-03, FR-05 | – | UAT-36 – 38 |

Every transition T1–T8 and every Must functional requirement is covered by at least one story.

## Definition of Done (per story)

- All acceptance criteria are met and demonstrated.
- Unit tests cover the domain rules involved (state machine, eligibility), including boundary values.
- Integration tests cover the API endpoint, including the wrong-role (403) case.
- Validation errors are returned as ProblemDetails.
- The matching UAT cases pass.
- The code is committed with a clear message, and CI is green.
