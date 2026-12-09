# LoanDesk – User Acceptance Test (UAT) Cases

| Item          | Value                                           |
|---------------|-------------------------------------------------|
| Document      | UAT Test Cases                                  |
| Version       | 0.6 (results of the automated run on the live site) |
| Date          | 2026-12-09                                      |
| Status        | Automated run complete; awaiting client sign-off |
| Related docs  | user-stories.md (US-01 – US-14), requirements.md |

---

## 1. Purpose and how to use this document

These tests let the client confirm that LoanDesk does what was agreed in the user stories. They are written for a **business user**: every step uses the web screens, and no technical tools are needed.

**How to run the tests**
1. Run the tests **in order**. Later tests use applications created by earlier ones. This mirrors a real loan's journey from application to decision.
2. Follow each step exactly and compare what you see with the **Expected result**.
3. In **Actual result**, write what happened. If it matched, "As expected" is enough.
4. Mark **Pass** if the actual result matches the expected result, otherwise **Fail**. For a failure, write down what you saw (take a screenshot if possible) and give it to the development team. Each failure is logged in DEBUGGING.md.
5. Screen and button names may differ slightly from this document once the screens are built. The document will be updated before the formal UAT run.

## 2. Test environment and data

| Item | Value |
|------|-------|
| Environment | LoanDesk demo site on Azure: https://loandesk-demo-q7r3.azurewebsites.net (fresh seed data, deployed 2026-12-09) |
| Browser | Latest Chrome or Edge |
| Time zone | All times on screen are Malaysia time (MYT) |

**Test accounts** (all fictional; passwords are given to the tester separately and are never written in this document)

| Account | Role |
|---------|------|
| `aminah@kedaimaju.demo` | Applicant – Kedai Maju Sdn Bhd |
| `raj@tekniksinar.demo` | Applicant – Teknik Sinar Sdn Bhd |
| `officer1@loandesk.demo` | Loan Officer |
| `approver1@loandesk.demo` | Approver |
| `officerapprover@loandesk.demo` | Loan Officer **and** Approver |
| `admin@loandesk.demo` | Admin |
| `tester.new@kedaimaju.demo` | Not yet registered – used in UAT-01 |

**Test files** (provided in the `docs/uat-files/` folder)

| File | Description |
|------|-------------|
| `financial-statement.pdf` | Valid PDF, about 1 MB |
| `ssm-certificate.pdf` | Valid PDF, about 200 KB |
| `exactly-5mb.pdf` | Valid PDF, exactly 5 MB |
| `too-large.pdf` | Valid PDF, about 6 MB |
| `not-really-a-pdf.pdf` | A Word document renamed to `.pdf` |
| `letter.docx` | A Word document |

**Seeded demo data.** Before the run, the environment contains these fictional applications (in addition to the accounts above). Dates are relative to the day the data was loaded; "day 0" is the first submission at 09:00 MYT.

| Applicant | Purpose | Amount | Status | History |
|-----------|---------|--------|--------|---------|
| Kedai Maju | Delivery van for the Shah Alam branch | RM 120,000 | Approved | The **8-entry path** of US-12: submitted day 0 09:00, info requested day 1 09:00, resubmitted day 4 09:00, recommended by officer1, approved by approver1 day 5 09:00. Total **5 days**, Info Requested 3 days, bank processing **2 days** |
| Teknik Sinar | CNC milling machine | RM 450,000 | Approved | No information request. Total **4 days**, bank processing **4 days** |
| Teknik Sinar | Factory extension | RM 900,000 | Rejected | Officer recommended reject. Total **6 days**, bank processing **6 days** |
| Kedai Maju | Working capital for festive season stock | RM 60,000 | Rejected | Info requested by officerapprover, 3 days waiting. Total **9 days**, bank processing **6 days** |
| Kedai Maju | Cold room for fresh produce | RM 85,000 | Pending Approval | Recommended by **officerapprover**, who therefore sees no approver actions on it (A-04) |
| Teknik Sinar | Delivery lorry | RM 300,000 | Pending Approval | Recommended approve by officer1 |
| Kedai Maju | Point-of-sale system upgrade | RM 35,000 | Info Requested | Waiting for the supplier quotation |
| Teknik Sinar | Forklift for the warehouse | RM 95,000 | Under Review | Picked up by officer1 |
| Teknik Sinar | Laser cutting machine | RM 250,000 | Submitted | Not yet picked up (outside the UAT-21 amount filter on purpose) |
| Kedai Maju | Renovation of the Klang shop | RM 75,000 | Draft | Partly filled in; not visible to staff |

**Date rule for company-age tests:** "today" means the day the test is run. Example: if the test is run on 15 Jan 2027, then "today minus 2 years" is 15 Jan 2025.

---

## 3. Test cases

### 3.1 Registration and login (US-01)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-01 | US-01 | 1. Open the LoanDesk home page and click **Register**.<br>2. Enter email `tester.new@kedaimaju.demo` and a password such as `Kedai#2026x`.<br>3. Click **Register**, then log in with the same details. | Registration succeeds. After logging in you see an empty "My applications" page. | *Automated run:* Registered and logged in; "My applications" is empty ("You have no applications yet"). | Pass |
| UAT-02 | US-01 | 1. Log out and click **Register**.<br>2. Enter email `aminah@kedaimaju.demo` (already exists) and any valid password.<br>3. Click **Register**. | Message "This email is already registered". No new account is created. | *Automated run:* Shown: "This email is already registered." Stayed on the registration page. | Pass |
| UAT-03 | US-01 | 1. Click **Register** and enter a new email with password `abc`.<br>2. Click **Register**. | The password rules are shown (at least 8 characters, mixed character types). The account is not created. | *Automated run:* Password rules shown: Passwords must be at least 8 characters. / Passwords must have at least one non alphanumeric character. / Passwords must have at least one digit ('0'-'9'). / Passwords must have at least one uppercase ('A'-'Z').. Logging in with it afterwards fails (no account). | Pass |
| UAT-04 | US-01 | 1. Log in as `aminah@kedaimaju.demo` with a wrong password.<br>2. Log in as `tester.new@kedaimaju.demo` (created in UAT-01) with a wrong password **5 times in a row**.<br>3. Immediately log in as `tester.new@kedaimaju.demo` with the **correct** password.<br>4. *(Optional)* Wait 15 minutes and log in again with the correct password. | 1: Message "Invalid email or password". You are not logged in.<br>2: Each attempt shows "Invalid email or password".<br>3: Login is still refused with the same message, because the account is locked for 15 minutes (NFR-01).<br>4: Login succeeds. | *Automated run:* Wrong password: "Invalid email or password." Five wrong attempts each showed the same message; the correct password was then refused with the same message (locked). Step 4 (after 15 minutes) not run. | Pass |

### 3.2 Draft and documents (US-02, US-03)

*Log in as `aminah@kedaimaju.demo` for UAT-05 to UAT-10.*

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-05 | US-02 | 1. Click **New application**.<br>2. Enter: Company `Kedai Maju Sdn Bhd`, SSM no. `202001012345`, date of incorporation **today minus 3 years**, industry `Retail`, annual revenue `850000`, amount `150000`, purpose `Purchase of delivery van`, tenure `36`.<br>3. Click **Save draft**. | The application is saved with status **Draft**. The timeline shows one entry, "Created". **Write down the application number:** ______ (called "App A" below). | *Automated run:* Saved as Draft; history has one entry "Application created". App A = 01a258a7-04dd-74c5-b8e3-db101abf4469. | Pass |
| UAT-06 | US-02 | 1. On App A, change the amount to `180000` and click **Save draft**.<br>2. Log out, log back in and open App A. | The amount shows RM 180,000.00 and the status is still **Draft**. | *Automated run:* After logging out and in again: amount 180,000.00, status Draft. | Pass |
| UAT-07 | US-02 | 1. On App A, type `-500` in the amount field and click **Save draft**. | An error appears next to the amount field. The saved amount is still RM 180,000.00. | *Automated run:* Error next to the amount: "Requested amount must be greater than zero.". Reloaded: amount still 180,000.00. | Pass |
| UAT-08 | US-03 | 1. On App A, upload `financial-statement.pdf`.<br>2. Upload `exactly-5mb.pdf`. | Both files appear in the document list with name, size and upload date. | *Automated run:* Both listed with name, size and upload date: financial-statement.pdf, 1.0 MB, 9 Dec 2026, 10:34 MYT \| exactly-5mb.pdf, 5.0 MB, 9 Dec 2026, 10:34 MYT | Pass |
| UAT-09 | US-03 | 1. On App A, upload `too-large.pdf`.<br>2. Upload `letter.docx`.<br>3. Upload `not-really-a-pdf.pdf`. | 1: "Maximum file size is 5 MB".<br>2 and 3: "Only PDF files are allowed".<br>None of these files are added to the list. | *Automated run:* too-large.pdf: "Maximum file size is 5 MB"; letter.docx: "Only PDF files are allowed"; not-really-a-pdf.pdf: "Only PDF files are allowed". The list still has 2 documents. | Pass |
| UAT-10 | US-03 | 1. On App A, upload `ssm-certificate.pdf` three times, so there are 5 documents in total.<br>2. Try to upload `ssm-certificate.pdf` a 6th time.<br>3. Delete `exactly-5mb.pdf` and two of the copies of `ssm-certificate.pdf`. | 2: "Maximum 5 documents per application"; the 6th file is not added.<br>3: The deleted files disappear. 2 documents remain. | *Automated run:* 6th upload: "Maximum 5 documents per application". After deleting 3: financial-statement.pdf, ssm-certificate.pdf. | Pass |

### 3.3 Submission and eligibility (US-04)

*Still logged in as `aminah@kedaimaju.demo`. UAT-11 to UAT-15 use a second application, "App B", which is never meant to pass.*

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-11 | US-04 | 1. Create **New application** "App B" with the same details as UAT-05, but **do not upload any documents**.<br>2. Click **Submit**. | Submission is refused with "At least one supporting document is required". Status stays **Draft**. | *Automated run:* Refused: "At least one supporting document is required.". Status Draft. App B = 01a258a7-2212-74df-baee-67d4bace12ac. | Pass |
| UAT-12 | US-04 | 1. On App B, upload `ssm-certificate.pdf`.<br>2. Set the amount to `19999.99` and click **Submit**.<br>3. Set the amount to `1000000.01` and click **Submit**. | Both attempts are refused with "Requested amount must be between RM 20,000 and RM 1,000,000". Status stays **Draft**. | *Automated run:* 19999.99: refused, 1000000.01: refused with "Requested amount must be between RM 20,000 and RM 1,000,000". Status Draft. | Pass |
| UAT-13 | US-04 | 1. On App B, set the amount to `20000`, set tenure to `5` and click **Submit**.<br>2. Set tenure to `61` and click **Submit**. | Both attempts are refused with a message that tenure must be 6 – 60 months. **No amount error is shown**, which confirms that RM 20,000 is accepted. | *Automated run:* Tenure 5 and 61 refused: "Tenure must be between 6 and 60 months.". No amount error, so RM 20,000 is accepted. | Pass |
| UAT-14 | US-04 | 1. On App B, set tenure to `60`, set date of incorporation to **today minus 2 years plus 1 day** (one day short of 2 years) and click **Submit**. | Refused with "Company must have been trading for at least 2 years". **No tenure error is shown**, which confirms that 60 months is accepted. | *Automated run:* Refused: "Company must have been trading for at least 2 years.". No tenure error, so 60 months is accepted. | Pass |
| UAT-15 | US-04 | 1. On App B, set amount `5000`, tenure `72`, incorporation **today minus 1 year** and click **Submit**. | **All three** errors (amount, tenure, company age) are shown together. Status stays **Draft**. | *Automated run:* All three shown together: Requested amount must be between RM 20,000 and RM 1,000,000. / Tenure must be between 6 and 60 months. / Company must have been trading for at least 2 years.. Status Draft. | Pass |
| UAT-16 | US-04 | 1. On App B, set amount `1000000`, tenure `6` and incorporation **exactly today minus 2 years**, then click **Submit**. | Submission succeeds and the status becomes **Submitted**. This confirms that the upper amount limit, the lower tenure limit and exactly 2 years are all accepted. | *Automated run:* RM 1,000,000, 6 months and exactly 2 years: submitted, status Submitted. | Pass |
| UAT-17 | US-04 | 1. Open App A (2 documents, amount RM 180,000, tenure 36) and click **Submit**.<br>2. Look for an **Edit** or **Save draft** button. | Status becomes **Submitted**, and the timeline shows "Submitted". Editing is no longer available. | *Automated run:* Status Submitted; history shows "Application submitted"; no Save draft or upload controls remain. | Pass |

### 3.4 Applicant visibility (US-05)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-18 | US-05 | 1. As `aminah@kedaimaju.demo`, open **My applications**. | Only Aminah's applications are listed (App A, App B and any seeded ones), each with company, amount, status and last updated date. | *Automated run:* 7 applications, all Kedai Maju Sdn Bhd (App A, App B and the 5 seeded), each with company, amount, status and last updated. | Pass |
| UAT-19 | US-05 | 1. Log in as `raj@tekniksinar.demo`.<br>2. In the browser address bar, replace the application number in the URL with App A's number and press Enter. | The page shows "Application not found". None of Aminah's details are visible. | *Automated run:* raj sees "Application not found"; none of Aminah's details appear. | Pass |

### 3.5 Loan Officer review (US-07, US-08, US-06, US-09)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-20 | US-07 | 1. Log in as `officer1@loandesk.demo` and open the **Review queue**. | Submitted and in-progress applications are listed, oldest submission first. **No Draft applications are shown.** | *Automated run:* 11 applications listed (statuses: Approved, Rejected, Pending Approval, Info Requested, Under Review, Submitted), ordered by first submission, oldest first; no Draft. | Pass |
| UAT-21 | US-07 | 1. In the queue, filter **Status = Submitted** and **Amount RM 100,000 – RM 200,000**. | Only Submitted applications with an amount in that range are shown. App A (RM 180,000) is included and App B (RM 1,000,000) is not. | *Automated run:* 1 row(s): Kedai Maju Sdn Bhd RM 180,000.00. App A included, App B (RM 1,000,000) not. | Pass |
| UAT-22 | US-07 | 1. Open App A and click **Start review**.<br>2. Click `financial-statement.pdf`. | Status becomes **Under Review**. The timeline shows the step with officer1's name. The PDF opens or downloads. | *Automated run:* Status Under Review; audit trail: "Review started" by officer1. financial-statement.pdf downloaded (1,048,576 bytes, identical size). | Pass |
| UAT-23 | US-08 | 1. On App A, click **Request information** with an empty comment.<br>2. Enter the comment `Please upload your 2025 audited accounts.` and click **Request information**. | 1: "A comment is required"; the status does not change.<br>2: Status becomes **Info Requested**, and the comment appears in the timeline. | *Automated run:* Empty: "A comment is required.", status unchanged. With the comment: Info Requested; the comment is in the audit trail. | Pass |
| UAT-24 | US-08 | 1. Open App B (status Submitted, not yet under review) and look for **Request information**. | The action is not available (or is refused) because the review has not started. Status stays **Submitted**. | *Automated run:* App B (Submitted) offers only: Start review. Request information is not available. | Pass |
| UAT-25 | US-06 | 1. Log in as `aminah@kedaimaju.demo` and open App A.<br>2. Read the message at the top.<br>3. Upload `ssm-certificate.pdf` and click **Resubmit**. | 2: The officer's comment "Please upload your 2025 audited accounts." is shown prominently.<br>3: Status becomes **Submitted**, and the timeline shows the resubmission. | *Automated run:* The bank's message "Please upload your 2025 audited accounts." is shown at the top. After upload and Resubmit: Submitted; history shows "Application resubmitted". | Pass |
| UAT-26 | US-09 | 1. Log in as `officer1@loandesk.demo`, open App A and click **Start review**.<br>2. Click **Recommend** without choosing Approve or Reject and without a comment.<br>3. Choose **Recommend approve**, enter `Healthy cash flow, 3 years of trading history.` and confirm. | 2: A validation message appears; the status does not change.<br>3: Status becomes **Pending Approval**. The timeline shows the recommendation and comment. | *Automated run:* Without a choice: "Choose Approve or Reject.", status unchanged. Then Pending Approval; audit trail: "Recommended: approve" with the comment. | Pass |

### 3.6 Approver decision (US-10, US-11)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-27 | US-10 | 1. Log in as `approver1@loandesk.demo`.<br>2. Look at the menu and open the **Approval queue**.<br>3. Open App A. | 2: Only **Pending Approval** applications are listed, each showing the officer's recommendation. There is no officer review queue in the menu.<br>3: All details, documents and the full timeline are shown read-only, with no edit controls. The only actions are **Approve**, **Reject** and **Return for review**. | *Automated run:* Menu: Approval queue, Dashboard. 3 Pending Approval applications, each with a recommendation. App A: details, documents and full audit trail read-only; actions only Approve, Reject, Return for review. | Pass |
| UAT-28 | US-11 | 1. On App A, click **Return for review** with an empty comment.<br>2. Enter `Please confirm the van quotation is attached.` and click **Return for review**. | 1: "A comment is required"; the status does not change.<br>2: Status becomes **Under Review**. App A leaves the approval queue. | *Automated run:* Empty: "A comment is required.", status unchanged. With the comment: Under Review, and App A left the approval queue. | Pass |
| UAT-29 | US-10, US-11 | 1. Log in as `officerapprover@loandesk.demo`.<br>2. Open App A in the review queue and click **Recommend approve** with comment `Quotation verified.`<br>3. Go to the **Approval queue** and open App A.<br>4. In Swagger (still logged in as `officerapprover`), call `POST /api/applications/{App A id}/approve` with reason `Test`, then `POST .../return-for-review` with comment `Test`. | 2: Status becomes **Pending Approval**.<br>3: App A is shown read-only with **no** Approve, Reject or Return for review buttons.<br>4: Both calls return **409**: "The user who recommended an application cannot make the final decision" and "The user who recommended an application cannot return it for review". Status stays **Pending Approval**. | *Automated run:* Recommended: Pending Approval. In the approval queue App A shows no Approve/Reject/Return buttons. Direct API calls (Swagger is off in Production): approve 409 "The user who recommended an application cannot make the final decision.", return 409 "The user who recommended an application cannot return it for review.". Status still Pending Approval. | Pass |
| UAT-30 | US-10 | 1. Log in as `approver1@loandesk.demo` and open App A.<br>2. Click **Approve** with an empty reason.<br>3. Enter `Meets credit policy; recommended by officer.` and click **Approve**. | 2: "A reason is required"; the status does not change.<br>3: Status becomes **Approved**, no further actions are available, and App A leaves the approval queue. The page still shows App A read-only, and its timeline shows approver1 and the reason (FR-30: the deciding approver keeps read-only access). That another approver cannot open it is covered by an automated test, as the demo data has only one approver-only user. | *Automated run:* Empty: "A reason is required.", unchanged. Then Approved with no actions; App A left the approval queue; approver1 can still open it read-only, and the audit trail shows approver1 with the reason. | Pass |
| UAT-31 | US-10 | 1. As `officer1@loandesk.demo`, open App B, click **Start review**, then **Recommend reject** with comment `Amount too high relative to revenue.`<br>2. Log in as `approver1@loandesk.demo`, open App B and click **Reject** with reason `Exposure exceeds 100% of annual revenue.` | Status becomes **Rejected**, no further actions are available, and App B leaves the approval queue. approver1 still sees App B read-only, with the timeline entry showing approver1's name and reason. | *Automated run:* Rejected with no further actions; App B left the approval queue; approver1 still sees it read-only with the entry "Rejected" by approver1 and the reason. | Pass |

### 3.7 Audit trail (US-12)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-32 | US-12 | 1. Log in as `officer1@loandesk.demo` and open App A from the Review queue (filter Status = Approved). | The timeline is shown **newest first**, and each entry shows person, role, MYT date and time, from-status, to-status and comment. **Expected entries for App A, listed here oldest to newest:** Created → Submitted → Under Review → Info Requested → Submitted → Under Review → Pending Approval → Under Review (returned) → Pending Approval → Approved. There is no edit or delete option on any entry. | *Automated run:* 10 entries, newest first; oldest to newest: Application created → Submitted by applicant → Review started → Information requested → Resubmitted by applicant → Review started → Recommended: approve → Returned for review → Recommended: approve → Approved. Each shows person, role, MYT time and statuses; no edit or delete controls. | Pass |
| UAT-33 | US-12 | 1. Compare App A's timeline before and after the refused attempts in UAT-29. | The refused attempts did **not** create a timeline entry. | *Automated run:* Audit trail had 9 entries before the refused attempts in UAT-29 and 9 after: no entry was created. | Pass |
| UAT-40 | US-05 | 1. Log in as `aminah@kedaimaju.demo` and open App A (Approved).<br>2. Read the timeline.<br>3. Open App B (Rejected). | 2: The status changes are shown, and so is the comment "Please upload your 2025 audited accounts." The texts "Healthy cash flow…", "Please confirm the van quotation…", "Quotation verified." and "Meets credit policy…" are **not** shown.<br>3: The message "Your application was not approved. Please contact the bank for details." is shown. The internal texts "Amount too high…" and "Exposure exceeds…" are **not** shown. | *Automated run:* App A: status changes and "Please upload your 2025 audited accounts." shown; none of the four internal texts. App B: "Your application was not approved. Please contact the bank for details."; no internal text. | Pass |

> **Note:** US-12 #1 describes the "8 entries" path without a return for review. App A has 10 entries because UAT-28 returned it once. The seeded application "Delivery van for the Shah Alam branch" (Kedai Maju, Approved, section 2) follows exactly the 8-entry path and can be used to check that case.

### 3.8 Dashboard (US-13)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-34 | US-13 | 1. Log in as `officer1@loandesk.demo` and open the **Dashboard**.<br>2. Compare the counts with the review queue (filter by each status). | The count per status matches the queue. Drafts are not counted. | *Automated run:* Counts match the queue for every status: Submitted 1, Under Review 1, Info Requested 1, Pending Approval 2, Approved 3, Rejected 3. No Draft count. | Pass |
| UAT-35 | US-13 | 1. On the Dashboard, read **Average total time** and **Average bank processing time**. | Six applications are decided by now: the four seeded ones (section 2) plus App A and App B. **Average total time: 4.0 days. Average bank processing time: 3.0 days.** Both are shown with one decimal.<br>*How these are calculated:* seeded totals 5 + 4 + 6 + 9 = 24 days and bank times 2 + 4 + 6 + 6 = 18 days; App A and App B add only hours, so 24 ÷ 6 = 4.0 and 18 ÷ 6 = 3.0. If App A and App B together took more than about 7 hours from submission to decision, the figures can show 4.1 and 3.1; recalculate with the seeded values above. On the seeded data alone (before any UAT application is decided) the dashboard shows 6.0 and 4.5. | *Automated run:* 6 decided. Average total time 4.0 days, average bank processing time 3.0 days (one decimal). | Pass |

### 3.9 Administration and access control (US-14, plus role checks from US-07, US-10, US-13)

| ID | Story | Steps | Expected result | Actual result | Pass/Fail |
|----|-------|-------|-----------------|---------------|-----------|
| UAT-36 | US-14 | 1. Log in as `admin@loandesk.demo` and open **Users**.<br>2. Create `officer2@loandesk.demo` with role **Loan Officer** and a temporary password.<br>3. Log out and log in as `officer2@loandesk.demo`. | officer2 can log in and sees the **Review queue** and **Dashboard**, but not the Approval queue or Users. | *Automated run:* officer2 created as Loan Officer, logged in; menu: Review queue, Dashboard (no Approval queue, no Users). | Pass |
| UAT-37 | US-14 | 1. As admin, remove the **Approver** role from `officerapprover@loandesk.demo`.<br>2. Log in as `officerapprover@loandesk.demo`. | The Approval queue no longer appears in the menu. | *Automated run:* Approver role removed; officerapprover's menu is now: Review queue, Dashboard. | Pass |
| UAT-38 | US-07, US-13, US-14 | 1. Log in as `aminah@kedaimaju.demo`.<br>2. Type the Review queue address, then the Dashboard address, then the Users address directly into the browser. | Each page shows "Access denied". No data is shown. | *Automated run:* Review queue, Dashboard and Users addresses each show "Access denied" with no data. | Pass |
| UAT-39 | US-10 | 1. Log in as `officer1@loandesk.demo` and type the Approval queue address directly into the browser. | "Access denied". | *Automated run:* officer1 typing the Approval queue address: "Access denied". | Pass |

---

## 4. Results summary

> **This was an automated run, not a manual run by a person.** The results in section 3 were recorded by an automated browser script (`tests/uat/run-uat.mjs`, Playwright driving Microsoft Edge). It follows the written steps through the real screens of the live site and records what it actually saw for each case. It does not replace the client's own acceptance: the sign-off in section 5 is for a human tester.

| Total cases | Passed | Failed | Not run | Run by | Date |
|-------------|--------|--------|---------|--------|------|
| 40 | 40 | 0 | 0 | Automated browser script (Playwright, Edge) | 2026-12-09 (started 10:35 MYT) |

- **Site:** https://loandesk-demo-q7r3.azurewebsites.net, Production configuration, fresh seed data from the first deployment.
- **Raw results:** `docs/uat-runs/2026-12-09-live-automated.json` (case ID, result, recorded actual result and duration). App A and App B were created during the run.
- **Deviations from the written steps:**
  - UAT-04, step 4 (logging in again after 15 minutes) was not run; the lockout itself was checked.
  - UAT-29 makes the refused approver calls directly against the API, because Swagger is switched off in Production. The screens were checked too: no Approve, Reject or Return buttons for the recommending user.
  - Cases run in the order UAT-01 to UAT-33, UAT-40, then UAT-34 to UAT-39, so that the dashboard figures in UAT-34/35 are read after every decision has been made.
- **Afterwards:** UAT-37 removes the Approver role from `officerapprover@loandesk.demo`; it was restored after the run with the same admin API call the Users screen makes, so the demo accounts match section 2 again. The applications, documents and the test accounts created by the run (`tester.new@kedaimaju.demo`, `officer2@loandesk.demo`) stay on the demo site.

**Defects found:** see DEBUGGING.md (each failure gets an entry with the matching UAT ID).

## 5. Sign-off

| Role | Name | Decision (Accept / Accept with conditions / Reject) | Date |
|------|------|-----------------------------------------------------|------|
| Client representative | | | |
| Business analyst | | | |

## 6. Coverage

| Story | UAT cases |
|-------|-----------|
| US-01 | UAT-01 – UAT-04 |
| US-02 | UAT-05 – UAT-07 |
| US-03 | UAT-08 – UAT-10 |
| US-04 | UAT-11 – UAT-17 |
| US-05 | UAT-18, UAT-19, UAT-40 |
| US-06 | UAT-25 |
| US-07 | UAT-20 – UAT-22, UAT-38 |
| US-08 | UAT-23, UAT-24 |
| US-09 | UAT-26 |
| US-10 | UAT-27, UAT-29 – UAT-31, UAT-39 |
| US-11 | UAT-28, UAT-29 |
| US-12 | UAT-32, UAT-33 |
| US-13 | UAT-34, UAT-35, UAT-38 |
| US-14 | UAT-36 – UAT-38 |

Every user story is covered by at least one UAT case. API-only checks (for example the exact 403 and 409 status codes) are covered by the automated integration tests rather than by UAT, because UAT checks behaviour a business user can see.
