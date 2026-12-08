# LoanDesk – Process Flow

| Item          | Value                                      |
|---------------|--------------------------------------------|
| Document      | Process Flow (As-Is and To-Be)             |
| Version       | 1.2 (dashboard implementation note)        |
| Date          | 2026-12-07                                 |
| Status        | Approved by client (2026-12-07)            |
| Related docs  | requirements.md (FR-40, FR-41, A-04, A-08 – A-12) |

The diagrams use Mermaid. They render on GitHub and in the VS Code Markdown preview (if the preview shows raw code, install the "Markdown Preview Mermaid Support" extension).

---

## 1. As-is process (manual)

Today the process runs on email, a PDF form and a shared Excel tracker. The pain points (P1–P5) refer back to the problem statement in requirements.md, section 1.

```mermaid
flowchart TD
    A1([Applicant downloads PDF form from bank website]) --> A2[Applicant fills form and emails it<br/>with attachments to the SME inbox]
    A2 --> O1[Loan Officer picks email from shared inbox]
    O1 --> O2[Officer adds a row to the Excel tracker]
    O2 --> O3{Form complete and<br/>policy criteria met?}
    O3 -- "No" --> O4[Officer emails applicant<br/>asking for missing information]
    O4 --> A3[Applicant replies by email<br/>days or weeks later]
    A3 --> O1
    O3 -- "Yes" --> O5[Officer writes a credit memo in Word<br/>and emails it to an Approver]
    O5 --> P1{{"P3: nothing stops the same person<br/>preparing and approving"}}
    P1 --> AP1{Approver decides}
    AP1 -- "Approve / Reject" --> AP2[Approver replies by email,<br/>reason often missing]
    AP2 --> O6[Officer updates Excel status<br/>and emails applicant]
    O6 --> E([End])

    O2 -.-> N1{{"P1: status lives in inboxes and Excel"}}
    A3 -.-> N2{{"P2: slow back-and-forth by email"}}
    AP2 -.-> N3{{"P4: no reliable audit trail"}}
    O6 -.-> N4{{"P5: management counts statuses by hand"}}
```

| ID | Pain point | How the to-be process solves it |
|----|------------|---------------------------------|
| P1 | No single source of truth | One database, and every application has a status visible to the applicant and staff |
| P2 | Slow request-for-information loop | The *Info Requested* status, with the officer's comment shown on the application page |
| P3 | No separation of duties | A separate *Pending Approval* step, and the system blocks the recommender from any approver action (A-04) |
| P4 | No audit trail | Every transition writes an append-only audit entry (FR-60) |
| P5 | No management information | Dashboard showing counts by status and average processing time (FR-70, FR-71) |

---

## 2. To-be process (LoanDesk)

Each subgraph is a swimlane for one role. The **SYSTEM** lane shows automatic checks that LoanDesk performs.

```mermaid
flowchart TD
    subgraph APPLICANT
        S([Start]) --> D1[Create draft application]
        D1 --> D2[Enter company and loan details,<br/>upload PDF documents]
        D2 --> D3[Click Submit]
        R1[See officer comment,<br/>update details or documents] --> R2[Click Resubmit]
    end

    subgraph SYSTEM
        C1{Required fields complete,<br/>at least 1 document,<br/>eligibility rules pass?}
        C2{Is approver the<br/>same user who<br/>recommended?}
        AU[(Audit entry written<br/>on every status change)]
    end

    subgraph LOAN_OFFICER [LOAN OFFICER]
        Q1[Application appears in review queue] --> Q2[Start review]
        Q2 --> Q3{Enough information?}
        Q3 -- "No" --> Q4[Request information<br/>with mandatory comment]
        Q3 -- "Yes" --> Q5[Recommend Approve or Reject<br/>with mandatory comment]
    end

    subgraph APPROVER
        AP1[Application appears in approval queue] --> AP2{Decision}
        AP2 -- "Approve / Reject<br/>with mandatory reason" --> C2
        AP2 -- "Return for review<br/>with comment (FR-33)" --> Q2
        C2 -- "Different user" --> F([Approved or Rejected - final])
    end

    D3 --> C1
    R2 --> C1
    C1 -- "No: show failed rules,<br/>stay in current status" --> D2
    C1 -- "Yes" --> Q1
    Q4 --> R1
    Q5 --> AP1
    C2 -- "Same user: blocked" --> AP1

    F -.-> AU
```

> **Note on the C1 "No" path:** an application that fails the checks on first submission stays in *Draft*. One that fails on resubmission stays in *Info Requested*. Either way the applicant edits it and tries again (A-09).

---

## 3. Application status lifecycle (state machine)

This diagram is the formal model that the domain layer will implement (FR-40).

```mermaid
stateDiagram-v2
    [*] --> Draft : Applicant creates
    Draft --> Submitted : Submit [checks pass]
    Submitted --> UnderReview : Officer starts review
    UnderReview --> InfoRequested : Officer requests info [comment]
    InfoRequested --> Submitted : Applicant resubmits [checks pass]
    UnderReview --> PendingApproval : Officer recommends [comment]
    PendingApproval --> UnderReview : Approver returns [comment, not recommender]
    PendingApproval --> Approved : Approver approves [reason, not recommender]
    PendingApproval --> Rejected : Approver rejects [reason, not recommender]
    Approved --> [*]
    Rejected --> [*]
```

### 3.1 Status definitions

| Status           | Meaning | Editable by applicant? | Whose queue |
|------------------|---------|------------------------|-------------|
| Draft            | Being prepared by the applicant; not visible to staff | Yes | Applicant |
| Submitted        | Submitted and waiting for an officer to pick it up | No | Loan Officer |
| UnderReview      | An officer is assessing it | No | Loan Officer |
| InfoRequested    | Waiting for the applicant to provide more information | Yes (A-08) | Applicant |
| PendingApproval  | The officer has recommended Approve or Reject and it is waiting for a final decision | No | Approver |
| Approved         | Final – the loan is approved (terminal) | No | – |
| Rejected         | Final – the loan is rejected (terminal) | No | – |

### 3.2 Transition table

This table is the single source of truth for the state machine. **Any combination of status and action that is not listed here is invalid and returns HTTP 409 Conflict (FR-41).**

| #  | From            | Action            | To              | Allowed role                | Guard conditions | Comment / reason |
|----|-----------------|-------------------|-----------------|-----------------------------|------------------|------------------|
| T1 | Draft           | Submit            | Submitted       | Applicant (owner only)      | Required fields complete; ≥ 1 PDF document; all eligibility rules pass | Optional |
| T2 | Submitted       | StartReview       | UnderReview     | Loan Officer                | – | Optional |
| T3 | UnderReview     | RequestInfo       | InfoRequested   | Loan Officer                | – | **Required** |
| T4 | InfoRequested   | Resubmit          | Submitted       | Applicant (owner only)      | Same checks as T1 | Optional |
| T5 | UnderReview     | Recommend         | PendingApproval | Loan Officer                | Recommendation = Approve or Reject | **Required** |
| T6 | PendingApproval | Approve           | Approved        | Approver                    | User ≠ user who made the latest recommendation (A-04) | **Required** |
| T7 | PendingApproval | Reject            | Rejected        | Approver                    | User ≠ user who made the latest recommendation (A-04) | **Required** |
| T8 | PendingApproval | ReturnForReview   | UnderReview     | Approver                    | User ≠ user who made the latest recommendation (A-04) | **Required** |

### 3.3 Errors and HTTP responses

Different failures return different status codes. The client can tell exactly what went wrong, and you can explain the choice of each code in an interview.

| Situation | Example | HTTP response |
|-----------|---------|---------------|
| Not logged in | No or expired token | **401 Unauthorized** |
| Wrong role for the action | An Applicant calls Approve | **403 Forbidden** |
| Not the owner | Applicant A tries to view Applicant B's application | **404 Not Found** (hides that the application exists – A-15) |
| Invalid transition | Approve while the status is Draft | **409 Conflict** |
| Four-eyes violation | The recommender tries to approve, reject or return their own recommendation | **409 Conflict** |
| Validation or eligibility failure | Missing comment; amount RM 5,000 | **400 Bad Request** with ProblemDetails listing each error |

### 3.4 What each transition records (audit, FR-60)

Every transition from T1 to T8 writes one audit entry containing:

| Field          | Example |
|----------------|---------|
| ApplicationId  | 42 |
| Action         | Recommend |
| FromStatus     | UnderReview |
| ToStatus       | PendingApproval |
| UserId / Name  | officer1@loandesk.demo |
| Role           | LoanOfficer |
| TimestampUtc   | 2026-12-07T03:15:00Z (shown as 11:15 MYT) |
| Comment        | "Recommend approve – 3 years of positive cash flow" |

Creating a draft also writes an initial entry (From = none, To = Draft), so the timeline starts at creation.

---

## 4. Processing-time definitions (for the dashboard, FR-71)

The dashboard shows two averages, calculated over applications that have reached Approved or Rejected:

| Metric | Definition | What it tells management |
|--------|------------|--------------------------|
| **Total time** | Final decision time (T6/T7) − **first** submission time (T1) | The applicant's end-to-end experience, including time the bank spent waiting for them |
| **Bank processing time** | Total time − the sum of all periods spent in *Info Requested* | How long the bank itself took; this is the figure an internal service-level target would use |

Both are calculated from audit-trail timestamps, so no extra columns are needed:

- An *Info Requested* period starts at a T3 entry (→ InfoRequested) and ends at the next T4 entry (InfoRequested → Submitted).
- **Worked example:** submitted 1 Dec 09:00, info requested 2 Dec 09:00, resubmitted 5 Dec 09:00, approved 6 Dec 09:00. Total time = 5 days. Info Requested = 3 days. Bank processing time = **2 days**.

> **Implementation (decided in the dashboard step):** both durations are recorded **once, when the application is decided** (T6/T7), in three columns: `DecidedAtUtc`, `TotalProcessingDays` and `BankProcessingDays`. The domain calculates them from the application's own audit trail at that moment; after a final decision nothing can change, so the stored values can never drift from the audit trail. The dashboard is then two plain SQL aggregates (`COUNT … GROUP BY Status` and `AVG(...)`), as FR-72 asks, and works identically on SQL Server and on the SQLite database used by the automated tests (date arithmetic in SQL differs between the two). Applications decided before this change were filled in by a data migration that uses the identity *time in Info Requested = Σ(end of each period) − Σ(start of each period)*, which avoids pairing rows in SQL.
