// Automated run of docs/uat-test-cases.md (UAT-01 to UAT-40) in a real browser.
//
// It follows the document step by step through the web screens, in the documented order,
// on a site with freshly seeded demo data. Every case records what was actually seen, so
// the run can be compared with the document line by line. It changes data (it registers
// users, creates and decides applications), so run it once per fresh database.
//
// Usage (PowerShell):
//   $env:UAT_BASE_URL = "https://<site>"            # default http://localhost:5199
//   $env:UAT_DEMO_PASSWORD = "<demo password>"      # never stored in the repository
//   npm run uat                                     # results in tests/uat/results/
// Optional: UAT_CHANNEL=chromium (default msedge), UAT_HEADED=1, UAT_SCREENSHOTS=<folder>.

import { chromium } from 'playwright'
import { mkdir, writeFile, stat } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const BASE = (process.env.UAT_BASE_URL ?? 'http://localhost:5199').replace(/\/$/, '')
const DEMO_PASSWORD = process.env.UAT_DEMO_PASSWORD
const SCREENSHOTS = process.env.UAT_SCREENSHOTS
const FILES = path.resolve(here, '../../docs/uat-files')
if (!DEMO_PASSWORD) throw new Error('Set UAT_DEMO_PASSWORD.')

const NEW_TESTER = 'tester.new@kedaimaju.demo'
const NEW_TESTER_PASSWORD = 'Kedai#2026x'          // given in UAT-01 itself
const OFFICER2_PASSWORD = 'Officer#2026x'          // a temporary password chosen in UAT-36
const users = {
  aminah: 'aminah@kedaimaju.demo', raj: 'raj@tekniksinar.demo', officer1: 'officer1@loandesk.demo',
  approver1: 'approver1@loandesk.demo', officerapprover: 'officerapprover@loandesk.demo', admin: 'admin@loandesk.demo',
}

// ----- dates: "today" is the Malaysian calendar day of the run --------------------------
const todayMyt = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Kuala_Lumpur' }).format(new Date())
function shift(isoDate, { years = 0, days = 0 }) {
  const [y, m, d] = isoDate.split('-').map(Number)
  const date = new Date(Date.UTC(y - years, m - 1, d))
  if (date.getUTCDate() !== d) date.setUTCDate(0) // 29 Feb minus a year -> 28 Feb
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

// ----- results ---------------------------------------------------------------------------
const results = []
const state = {} // App A / App B ids and values carried between cases, as the document does
async function uat(id, run) {
  const started = Date.now()
  try {
    const actual = await run()
    results.push({ id, result: 'Pass', actual })
    console.log(`PASS ${id}: ${actual}`)
  } catch (error) {
    const actual = error instanceof UatFailure ? error.message : `Error: ${error.message.split('\n')[0]}`
    results.push({ id, result: 'Fail', actual })
    console.log(`FAIL ${id}: ${actual}`)
    await screenshotOnFailure(id)
  } finally {
    results.at(-1).seconds = Math.round((Date.now() - started) / 1000)
  }
}
class UatFailure extends Error {}
function check(condition, message) { if (!condition) throw new UatFailure(message) }

// ----- browser helpers -------------------------------------------------------------------
const browser = await chromium.launch({
  channel: process.env.UAT_CHANNEL === 'chromium' ? undefined : (process.env.UAT_CHANNEL ?? 'msedge'),
  headless: !process.env.UAT_HEADED,
})
let context
let page
async function freshPage() {
  await context?.close()
  // A new context is a new browser profile: no session from the previous user survives.
  context = await browser.newContext({ baseURL: BASE, viewport: { width: 1280, height: 860 }, acceptDownloads: true })
  context.setDefaultTimeout(90_000) // the free plan may need a cold start and a database resume
  page = await context.newPage()
  return page
}
async function screenshotOnFailure(id) {
  if (!page) return
  const dir = path.join(here, 'results', 'failures')
  await mkdir(dir, { recursive: true })
  await page.screenshot({ path: path.join(dir, `${id}.png`), fullPage: true }).catch(() => {})
}
async function shot(name) {
  if (!SCREENSHOTS) return
  await mkdir(SCREENSHOTS, { recursive: true })
  await page.waitForTimeout(300)
  await page.screenshot({ path: path.join(SCREENSHOTS, `${name}.png`) })
}

async function login(email, password = DEMO_PASSWORD) {
  await freshPage()
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Log in' }).click()
  await page.waitForURL((url) => !url.pathname.startsWith('/login'))
  await page.getByRole('navigation', { name: 'Main menu' }).waitFor()
}
async function tryLogin(email, password) {
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  const response = page.waitForResponse((r) => r.url().endsWith('/api/auth/login'))
  await page.getByRole('button', { name: 'Log in' }).click()
  return (await response).status()
}
async function logout() {
  await page.getByRole('button', { name: 'Log out' }).click()
  await page.waitForURL(/\/login/)
}
const menu = async () => page.getByRole('navigation', { name: 'Main menu' }).getByRole('link').allTextContents()
const status = async () => (await page.locator('.page-title .badge').textContent()).trim()
const alerts = async () => (await page.getByRole('alert').allTextContents()).join(' | ')
const submitErrors = async () => page.locator('.notice.error li').allTextContents()
// Applicant forms list errors as <li>; the staff comment fields show one <p class="field-errors"> per message.
const fieldErrors = (label) =>
  page.locator('.field').filter({ has: page.getByLabel(label, { exact: true }) })
    .locator('ul.field-errors li, p.field-errors').allTextContents()

/** Waits until the screen shows the expected state (the API answers before React re-renders). */
async function waitUntil(read, ok, what, timeout = 20_000) {
  const until = Date.now() + timeout
  let last
  while (Date.now() < until) {
    last = await read()
    if (ok(last)) return last
    await page.waitForTimeout(250)
  }
  throw new UatFailure(`${what} (last seen: ${JSON.stringify(last)})`)
}
const documentNames = async () =>
  page.locator('section.card', { has: page.getByRole('heading', { name: 'Supporting documents' }) })
    .locator('tbody tr td:first-child').allTextContents()
function waitForApi(method, part) {
  return page.waitForResponse((r) => r.request().method() === method && r.url().includes(part))
}
async function clickAndWait(locator, method, part) {
  // Both awaited together, so a failed click never leaves a dangling listener behind.
  const [response] = await Promise.all([waitForApi(method, part), locator.click()])
  return response
}
async function setDetail(label, value) {
  await page.getByLabel(label, { exact: true }).fill(String(value))
}
async function upload(file) {
  const before = (await documentNames()).length
  const [response] = await Promise.all([
    waitForApi('POST', '/documents'), page.locator('#upload').setInputFiles(path.join(FILES, file))])
  if (response.status() === 201) {
    await waitUntil(documentNames, (names) => names.length === before + 1, `${file} did not appear in the list`)
  } else {
    await page.getByRole('alert').first().waitFor()
  }
  return response.status()
}
const saveDraft = () => clickAndWait(page.getByRole('button', { name: 'Save draft' }), 'PUT', '/api/my/applications/')
const submit = (name = 'Submit') => clickAndWait(page.getByRole('button', { name, exact: true }), 'POST', '/submit')
async function openMyApplication(id) {
  await page.goto(`/my/applications/${id}`)
  await page.locator('.page-title .badge').waitFor()
}
async function openStaffApplication(id) {
  await page.goto(`/applications/${id}`)
  await page.locator('.page-title .badge').waitFor()
}
async function auditEntries() {
  const list = page.getByRole('list', { name: 'Audit trail' })
  await list.waitFor()
  return list.getByRole('listitem').allTextContents()
}
const newestAuditEntry = (expected) =>
  waitUntil(async () => (await auditEntries())[0], (e) => expected.every((t) => e?.includes(t)),
    `Newest audit entry does not show ${expected.join(' + ')}`)
const newestHistoryEntry = (expected) =>
  waitUntil(async () => (await page.getByRole('list', { name: 'History' }).getByRole('listitem').allTextContents())[0],
    (e) => e?.includes(expected), `Newest history entry is not "${expected}"`)
async function staffAction(button, method, part) {
  return clickAndWait(page.getByRole('button', { name: button, exact: true }), method, part)
}
async function apiAs(email, method, apiPath, body) {
  // Swagger is switched off in Production, so the API is called directly, as Swagger would.
  const login = await page.request.post('/api/auth/login', { data: { email, password: DEMO_PASSWORD } })
  const { accessToken } = await login.json()
  const response = await page.request.fetch(apiPath, {
    method, data: body, headers: { Authorization: `Bearer ${accessToken}` },
  })
  return { status: response.status(), body: await response.json().catch(() => ({})) }
}
async function queueRows() {
  await page.locator('table tbody tr, p.card.muted').first().waitFor()
  return page.locator('table tbody tr').evaluateAll((rows) => rows.map((r) => {
    const cells = [...r.querySelectorAll('td')].map((c) => c.textContent.trim())
    return { company: cells[0], amount: cells[1], status: cells[3], recommendation: cells[4], submitted: cells[5],
             href: r.querySelector('a')?.getAttribute('href') }
  }))
}
const amountOf = (text) => Number(text.replace(/[^0-9.]/g, ''))

// ===== 3.1 Registration and login (US-01) ================================================
await uat('UAT-01', async () => {
  await freshPage()
  await page.goto('/')
  await page.getByRole('link', { name: 'Register' }).click()
  await page.getByLabel('Email').fill(NEW_TESTER)
  await page.getByLabel('Password').fill(NEW_TESTER_PASSWORD)
  await page.getByRole('button', { name: 'Register' }).click()
  await page.getByText('Registration successful. Please log in.').waitFor()
  check(await tryLogin(NEW_TESTER, NEW_TESTER_PASSWORD) === 200, 'Login after registration failed')
  await page.getByRole('heading', { name: 'My applications' }).waitFor()
  await page.getByText('You have no applications yet').waitFor()
  await shot('01-login-and-register')
  return 'Registered and logged in; "My applications" is empty ("You have no applications yet").'
})

await uat('UAT-02', async () => {
  await logout()
  await page.getByRole('link', { name: 'Register' }).click()
  await page.getByLabel('Email').fill(users.aminah)
  await page.getByLabel('Password').fill('Another#2026x')
  await page.getByRole('button', { name: 'Register' }).click()
  const message = page.getByText('This email is already registered.')
  await message.waitFor()
  check(page.url().includes('/register'), 'Left the registration page')
  return 'Shown: "This email is already registered." Stayed on the registration page.'
})

await uat('UAT-03', async () => {
  await page.getByLabel('Email').fill('tester.weak@kedaimaju.demo')
  await page.getByLabel('Password').fill('abc')
  const response = waitForApi('POST', '/api/auth/register')
  await page.getByRole('button', { name: 'Register' }).click()
  check((await response).status() === 400, 'Registration was not refused')
  const rules = await fieldErrors('Password')
  check(rules.some((r) => /8 characters/.test(r)), `Password rules not shown: ${rules.join('; ')}`)
  await page.goto('/login')
  check(await tryLogin('tester.weak@kedaimaju.demo', 'abc') === 401, 'An account was created anyway')
  return `Password rules shown: ${rules.join(' / ')}. Logging in with it afterwards fails (no account).`
})

await uat('UAT-04', async () => {
  await freshPage()
  await page.goto('/login')
  check(await tryLogin(users.aminah, 'Wrong#Password1') === 401, 'Wrong password was accepted')
  await page.getByText('Invalid email or password.').waitFor()
  const messages = []
  for (let attempt = 1; attempt <= 5; attempt++) {
    check(await tryLogin(NEW_TESTER, `Wrong#Password${attempt}`) === 401, `Attempt ${attempt} was accepted`)
    messages.push(await page.getByRole('alert').textContent())
  }
  check(messages.every((m) => m.includes('Invalid email or password.')), `Unexpected messages: ${messages}`)
  check(await tryLogin(NEW_TESTER, NEW_TESTER_PASSWORD) === 401, 'Correct password accepted while locked')
  check((await page.getByRole('alert').textContent()).includes('Invalid email or password.'), 'Locked message differs')
  return 'Wrong password: "Invalid email or password." Five wrong attempts each showed the same message; the ' +
    'correct password was then refused with the same message (locked). Step 4 (after 15 minutes) not run.'
})

// ===== 3.2 Draft and documents (US-02, US-03) ============================================
async function fillAppDetails(amount) {
  await setDetail('Company name', 'Kedai Maju Sdn Bhd')
  await setDetail('SSM registration number', '202001012345')
  await setDetail('Date of incorporation', shift(todayMyt, { years: 3 }))
  await setDetail('Industry', 'Retail')
  await setDetail('Annual revenue (RM)', 850000)
  await setDetail('Requested amount (RM)', amount)
  await setDetail('Purpose of the loan', 'Purchase of delivery van')
  await setDetail('Tenure (months)', 36)
}
async function newApplication() {
  await page.goto('/my/applications')
  await page.getByRole('link', { name: 'New application' }).click()
  await fillAppDetails(150000)
  await page.getByRole('button', { name: 'Save draft' }).click()
  await page.waitForURL(/\/my\/applications\/[0-9a-f-]{36}$/)
  await page.locator('.page-title .badge').waitFor()
  return page.url().split('/').at(-1)
}

await uat('UAT-05', async () => {
  await login(users.aminah)
  state.appA = await newApplication()
  check(await status() === 'Draft', `Status is ${await status()}`)
  const history = await page.getByRole('list', { name: 'History' }).getByRole('listitem').allTextContents()
  check(history.length === 1 && history[0].includes('Application created'), `History: ${history}`)
  return `Saved as Draft; history has one entry "Application created". App A = ${state.appA}.`
})

await uat('UAT-06', async () => {
  await setDetail('Requested amount (RM)', 180000)
  check((await saveDraft()).status() === 200, 'Save failed')
  await logout()
  await login(users.aminah)
  await openMyApplication(state.appA)
  const amount = Number(await page.getByLabel('Requested amount (RM)').inputValue())
  check(amount === 180000 && await status() === 'Draft', `Amount ${amount}, status ${await status()}`)
  return 'After logging out and in again: amount 180,000.00, status Draft.'
})

await uat('UAT-07', async () => {
  await setDetail('Requested amount (RM)', -500)
  check((await saveDraft()).status() === 400, 'Negative amount was saved')
  const errors = await fieldErrors('Requested amount (RM)')
  check(errors.length > 0, 'No error next to the amount field')
  await openMyApplication(state.appA)
  const saved = Number(await page.getByLabel('Requested amount (RM)').inputValue())
  check(saved === 180000, `Saved amount is ${saved}`)
  return `Error next to the amount: "${errors.join(' ')}". Reloaded: amount still 180,000.00.`
})

await uat('UAT-08', async () => {
  check(await upload('financial-statement.pdf') === 201, 'Upload of financial-statement.pdf failed')
  check(await upload('exactly-5mb.pdf') === 201, 'Upload of exactly-5mb.pdf (5 MB) failed')
  const rows = await page.locator('section.card', { has: page.getByRole('heading', { name: 'Supporting documents' }) })
    .locator('tbody tr').evaluateAll((trs) => trs.map((tr) =>
      [...tr.querySelectorAll('td')].slice(0, 3).map((td) => td.textContent.trim()).join(', ')))
  check(rows.length === 2 && rows[0].includes('financial-statement.pdf') && rows[1].includes('exactly-5mb.pdf'), `Rows: ${rows}`)
  check(rows.every((r) => /MB|KB/.test(r) && /MYT/.test(r)), 'Size or upload date missing')
  await shot('02-applicant-draft-with-documents')
  return `Both listed with name, size and upload date: ${rows.join(' | ')}`
})

await uat('UAT-09', async () => {
  const seen = []
  for (const [file, expected] of [['too-large.pdf', 'Maximum file size is 5 MB'],
    ['letter.docx', 'Only PDF files are allowed'], ['not-really-a-pdf.pdf', 'Only PDF files are allowed']]) {
    check(await upload(file) === 400, `${file} was accepted`)
    const text = await alerts()
    check(text.includes(expected), `${file}: "${text}"`)
    seen.push(`${file}: "${expected}"`)
  }
  check((await documentNames()).length === 2, 'A refused file was added')
  return `${seen.join('; ')}. The list still has 2 documents.`
})

await uat('UAT-10', async () => {
  for (let i = 0; i < 3; i++) check(await upload('ssm-certificate.pdf') === 201, 'ssm-certificate.pdf upload failed')
  check((await documentNames()).length === 5, 'Not 5 documents')
  check(await upload('ssm-certificate.pdf') === 400, '6th document was accepted')
  const sixth = await alerts()
  check(sixth.includes('Maximum 5 documents per application'), `6th: "${sixth}"`)
  for (const name of ['exactly-5mb.pdf', 'ssm-certificate.pdf', 'ssm-certificate.pdf']) {
    const before = (await documentNames()).length
    await clickAndWait(page.getByRole('button', { name: `Delete ${name}` }).first(), 'DELETE', '/documents/')
    await waitUntil(documentNames, (names) => names.length === before - 1, `${name} was not removed`)
  }
  const remaining = await documentNames()
  check(remaining.length === 2, `Remaining: ${remaining}`)
  return `6th upload: "Maximum 5 documents per application". After deleting 3: ${remaining.join(', ')}.`
})

// ===== 3.3 Submission and eligibility (US-04) ============================================
await uat('UAT-11', async () => {
  state.appB = await newApplication()
  const response = await submit()
  check(response.status() === 400, 'Submitted without documents')
  const errors = await submitErrors()
  check(errors.some((e) => e.includes('At least one supporting document is required')), `Errors: ${errors}`)
  check(await status() === 'Draft', 'Status changed')
  return `Refused: "${errors.join('; ')}". Status Draft. App B = ${state.appB}.`
})

const amountError = 'Requested amount must be between RM 20,000 and RM 1,000,000'
await uat('UAT-12', async () => {
  check(await upload('ssm-certificate.pdf') === 201, 'Upload failed')
  const seen = []
  for (const amount of ['19999.99', '1000000.01']) {
    await setDetail('Requested amount (RM)', amount)
    check((await submit()).status() === 400, `${amount} was accepted`)
    const errors = await submitErrors()
    check(errors.some((e) => e.includes(amountError)), `${amount}: ${errors}`)
    seen.push(`${amount}: refused`)
  }
  check(await status() === 'Draft', 'Status changed')
  return `${seen.join(', ')} with "${amountError}". Status Draft.`
})

await uat('UAT-13', async () => {
  await setDetail('Requested amount (RM)', 20000)
  const seen = []
  for (const tenure of [5, 61]) {
    await setDetail('Tenure (months)', tenure)
    check((await submit()).status() === 400, `Tenure ${tenure} was accepted`)
    const errors = await submitErrors()
    check(errors.some((e) => /tenure/i.test(e) && /6/.test(e) && /60/.test(e)), `Tenure ${tenure}: ${errors}`)
    check(!errors.some((e) => e.includes(amountError)), 'An amount error was shown for RM 20,000')
    seen.push(errors.join('; '))
  }
  return `Tenure 5 and 61 refused: "${seen[0]}". No amount error, so RM 20,000 is accepted.`
})

await uat('UAT-14', async () => {
  await setDetail('Tenure (months)', 60)
  await setDetail('Date of incorporation', shift(todayMyt, { years: 2, days: 1 }))
  check((await submit()).status() === 400, 'Company younger than 2 years was accepted')
  const errors = await submitErrors()
  check(errors.some((e) => e.includes('Company must have been trading for at least 2 years')), `Errors: ${errors}`)
  check(!errors.some((e) => /tenure/i.test(e)), 'A tenure error was shown for 60 months')
  return `Refused: "${errors.join('; ')}". No tenure error, so 60 months is accepted.`
})

await uat('UAT-15', async () => {
  await setDetail('Requested amount (RM)', 5000)
  await setDetail('Tenure (months)', 72)
  await setDetail('Date of incorporation', shift(todayMyt, { years: 1 }))
  check((await submit()).status() === 400, 'Accepted')
  const errors = await submitErrors()
  check(errors.length === 3, `Expected 3 errors, got ${errors.length}: ${errors}`)
  check(await status() === 'Draft', 'Status changed')
  return `All three shown together: ${errors.join(' / ')}. Status Draft.`
})

await uat('UAT-16', async () => {
  await setDetail('Requested amount (RM)', 1000000)
  await setDetail('Tenure (months)', 6)
  await setDetail('Date of incorporation', shift(todayMyt, { years: 2 }))
  check((await submit()).status() === 200, `Refused: ${await submitErrors()}`)
  await page.locator('.page-title .badge', { hasText: 'Submitted' }).waitFor()
  return 'RM 1,000,000, 6 months and exactly 2 years: submitted, status Submitted.'
})

await uat('UAT-17', async () => {
  await openMyApplication(state.appA)
  check((await submit()).status() === 200, `Refused: ${await submitErrors()}`)
  await page.locator('.page-title .badge', { hasText: 'Submitted' }).waitFor()
  await newestHistoryEntry('Application submitted')
  check(await page.getByRole('button', { name: 'Save draft' }).count() === 0, 'Save draft still offered')
  check(await page.locator('#upload').count() === 0, 'Upload still offered')
  return 'Status Submitted; history shows "Application submitted"; no Save draft or upload controls remain.'
})

// ===== 3.4 Applicant visibility (US-05) ==================================================
await uat('UAT-18', async () => {
  await page.goto('/my/applications')
  await page.locator('table tbody tr').first().waitFor()
  const rows = await page.locator('table tbody tr').evaluateAll((trs) => trs.map((tr) =>
    [...tr.querySelectorAll('td')].map((td) => td.textContent.trim())))
  check(rows.every((r) => r[0] === 'Kedai Maju Sdn Bhd'), `Other companies listed: ${rows.map((r) => r[0])}`)
  check(rows.every((r) => r.length === 4 && r.every((cell) => cell !== '')), 'A column is empty')
  const hrefs = await page.locator('table tbody a').evaluateAll((as) => as.map((a) => a.getAttribute('href')))
  check(hrefs.some((h) => h.endsWith(state.appA)) && hrefs.some((h) => h.endsWith(state.appB)), 'App A or B missing')
  check(rows.length === 7, `Expected 7 (App A, App B, 5 seeded), got ${rows.length}`)
  return `7 applications, all Kedai Maju Sdn Bhd (App A, App B and the 5 seeded), each with company, amount, status and last updated.`
})

await uat('UAT-19', async () => {
  await login(users.raj)
  await page.goto(`/my/applications/${state.appA}`)
  await page.getByRole('heading', { name: 'Application not found' }).waitFor()
  const body = await page.locator('main, body').first().textContent()
  check(!body.includes('Kedai Maju') && !body.includes('180,000'), 'Some of Aminah\'s details are visible')
  return 'raj sees "Application not found"; none of Aminah\'s details appear.'
})

// ===== 3.5 Loan Officer review (US-07, US-08, US-06, US-09) ==============================
await uat('UAT-20', async () => {
  await login(users.officer1)
  await page.getByRole('link', { name: 'Review queue' }).click()
  const rows = await queueRows()
  check(rows.length > 0 && rows.every((r) => r.status !== 'Draft'), 'A Draft is listed')
  const order = await apiAs(users.officer1, 'GET', '/api/applications/review-queue?pageSize=100')
  const times = order.body.items.map((i) => i.submittedAtUtc)
  check(times.every((t, i) => i === 0 || t >= times[i - 1]), 'Not oldest submission first')
  await shot('03-review-queue')
  return `${rows.length} applications listed (statuses: ${[...new Set(rows.map((r) => r.status))].join(', ')}), ` +
    'ordered by first submission, oldest first; no Draft.'
})

await uat('UAT-21', async () => {
  await page.getByLabel('Status').selectOption({ label: 'Submitted' })
  await page.getByLabel('Amount from (RM)').fill('100000')
  await page.getByLabel('Amount to (RM)').fill('200000')
  await clickAndWait(page.getByRole('button', { name: 'Apply' }), 'GET', 'review-queue?')
  await page.waitForTimeout(300)
  const rows = await queueRows()
  check(rows.every((r) => r.status === 'Submitted' && amountOf(r.amount) >= 100000 && amountOf(r.amount) <= 200000),
    `Row outside the filter: ${JSON.stringify(rows)}`)
  check(rows.some((r) => r.href.endsWith(state.appA)), 'App A missing')
  check(!rows.some((r) => r.href.endsWith(state.appB)), 'App B shown')
  return `${rows.length} row(s): ${rows.map((r) => `${r.company} ${r.amount}`).join(', ')}. App A included, App B (RM 1,000,000) not.`
})

await uat('UAT-22', async () => {
  await page.locator(`a[href="/applications/${state.appA}"]`).click()
  await page.locator('.page-title .badge').waitFor()
  await staffAction('Start review', 'POST', '/start-review')
  await page.locator('.page-title .badge', { hasText: 'Under Review' }).waitFor()
  await newestAuditEntry(['Review started', users.officer1])
  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download financial-statement.pdf' }).click()
  const file = await download
  const saved = path.join(here, 'results', 'downloads', file.suggestedFilename())
  await file.saveAs(saved)
  const size = (await stat(saved)).size
  check(file.suggestedFilename() === 'financial-statement.pdf' && size === 1048576, `Downloaded ${file.suggestedFilename()} (${size} bytes)`)
  return `Status Under Review; audit trail: "Review started" by officer1. financial-statement.pdf downloaded (1,048,576 bytes, identical size).`
})

await uat('UAT-23', async () => {
  check((await staffAction('Request information', 'POST', '/request-info')).status() === 400, 'Empty comment accepted')
  const errors = await fieldErrors('Comment to the applicant')
  check(errors.includes('A comment is required.'), `Errors: ${errors}`)
  check(await status() === 'Under Review', 'Status changed')
  await page.getByLabel('Comment to the applicant').fill('Please upload your 2025 audited accounts.')
  await staffAction('Request information', 'POST', '/request-info')
  await page.locator('.page-title .badge', { hasText: 'Info Requested' }).waitFor()
  await newestAuditEntry(['Information requested', 'Please upload your 2025 audited accounts.'])
  return 'Empty: "A comment is required.", status unchanged. With the comment: Info Requested; the comment is in the audit trail.'
})

await uat('UAT-24', async () => {
  await openStaffApplication(state.appB)
  check(await status() === 'Submitted', `App B is ${await status()}`)
  const buttons = await page.getByRole('region', { name: 'Actions' }).getByRole('button').allTextContents()
  check(!buttons.includes('Request information'), 'Request information is offered')
  return `App B (Submitted) offers only: ${buttons.join(', ')}. Request information is not available.`
})

await uat('UAT-25', async () => {
  await login(users.aminah)
  await openMyApplication(state.appA)
  const notice = await page.getByRole('status').filter({ hasText: 'Message from the bank' }).textContent()
  check(notice.includes('Please upload your 2025 audited accounts.'), `Notice: ${notice}`)
  await shot('04-applicant-info-requested')
  check(await upload('ssm-certificate.pdf') === 201, 'Upload failed')
  check((await submit('Resubmit')).status() === 200, `Refused: ${await submitErrors()}`)
  await page.locator('.page-title .badge', { hasText: 'Submitted' }).waitFor()
  await newestHistoryEntry('Application resubmitted')
  return 'The bank\'s message "Please upload your 2025 audited accounts." is shown at the top. After upload and Resubmit: Submitted; history shows "Application resubmitted".'
})

await uat('UAT-26', async () => {
  await login(users.officer1)
  await openStaffApplication(state.appA)
  await staffAction('Start review', 'POST', '/start-review')
  await page.locator('.page-title .badge', { hasText: 'Under Review' }).waitFor()
  check((await staffAction('Recommend', 'POST', '/recommend')).status() === 400, 'Empty recommendation accepted')
  await page.getByText('Choose Approve or Reject.').waitFor()
  check(await status() === 'Under Review', 'Status changed')
  await page.getByLabel('Recommend approve').check()
  await page.getByLabel('Comment for the approver').fill('Healthy cash flow, 3 years of trading history.')
  await staffAction('Recommend', 'POST', '/recommend')
  await page.locator('.page-title .badge', { hasText: 'Pending Approval' }).waitFor()
  await newestAuditEntry(['Recommended: approve', 'Healthy cash flow'])
  return 'Without a choice: "Choose Approve or Reject.", status unchanged. Then Pending Approval; audit trail: "Recommended: approve" with the comment.'
})

// ===== 3.6 Approver decision (US-10, US-11) ==============================================
await uat('UAT-27', async () => {
  await login(users.approver1)
  const items = await menu()
  check(items.includes('Approval queue') && !items.includes('Review queue'), `Menu: ${items}`)
  await page.getByRole('link', { name: 'Approval queue' }).click()
  const rows = await queueRows()
  check(rows.length > 0 && rows.every((r) => r.status === 'Pending Approval' && r.recommendation !== '–'),
    `Rows: ${JSON.stringify(rows)}`)
  await shot('05-approval-queue')
  await page.locator(`a[href="/applications/${state.appA}"]`).click()
  await page.locator('.page-title .badge').waitFor()
  check(await page.getByRole('textbox', { name: 'Company name' }).count() === 0, 'Details are editable')
  check((await documentNames()).length >= 2, 'Documents missing')
  check((await auditEntries()).length >= 7, 'Audit trail incomplete')
  const buttons = await page.getByRole('region', { name: 'Actions' }).getByRole('button').allTextContents()
  check(JSON.stringify(buttons) === JSON.stringify(['Approve', 'Reject', 'Return for review']), `Buttons: ${buttons}`)
  await shot('06-approver-application')
  return `Menu: ${items.join(', ')}. ${rows.length} Pending Approval applications, each with a recommendation. ` +
    'App A: details, documents and full audit trail read-only; actions only Approve, Reject, Return for review.'
})

await uat('UAT-28', async () => {
  check((await staffAction('Return for review', 'POST', '/return-for-review')).status() === 400, 'Empty comment accepted')
  check((await fieldErrors('Comment to the loan officer')).includes('A comment is required.'), 'No "A comment is required."')
  check(await status() === 'Pending Approval', 'Status changed')
  await page.getByLabel('Comment to the loan officer').fill('Please confirm the van quotation is attached.')
  await staffAction('Return for review', 'POST', '/return-for-review')
  await page.locator('.page-title .badge', { hasText: 'Under Review' }).waitFor()
  await page.getByRole('link', { name: 'Approval queue' }).first().click()
  await queueRows()
  check(await page.locator(`a[href="/applications/${state.appA}"]`).count() === 0, 'App A still in the approval queue')
  return 'Empty: "A comment is required.", status unchanged. With the comment: Under Review, and App A left the approval queue.'
})

await uat('UAT-29', async () => {
  await login(users.officerapprover)
  await openStaffApplication(state.appA)
  await page.getByLabel('Recommend approve').check()
  await page.getByLabel('Comment for the approver').fill('Quotation verified.')
  await staffAction('Recommend', 'POST', '/recommend')
  await page.locator('.page-title .badge', { hasText: 'Pending Approval' }).waitFor()
  await page.getByRole('link', { name: 'Approval queue' }).click()
  await page.locator(`a[href="/applications/${state.appA}"]`).click()
  await page.locator('.page-title .badge').waitFor()
  await page.getByText("Officer's recommendation: Approve").waitFor()
  check(await page.getByRole('region', { name: 'Actions' }).count() === 0, 'Approver actions are offered to the recommender')
  state.entriesBeforeRefusals = (await auditEntries()).length
  const approve = await apiAs(users.officerapprover, 'POST', `/api/applications/${state.appA}/approve`, { reason: 'Test' })
  const ret = await apiAs(users.officerapprover, 'POST', `/api/applications/${state.appA}/return-for-review`, { comment: 'Test' })
  check(approve.status === 409 && approve.body.title === 'The user who recommended an application cannot make the final decision.',
    `Approve: ${approve.status} ${approve.body.title}`)
  check(ret.status === 409 && ret.body.title === 'The user who recommended an application cannot return it for review.',
    `Return: ${ret.status} ${ret.body.title}`)
  await openStaffApplication(state.appA)
  check(await status() === 'Pending Approval', 'Status changed')
  state.entriesAfterRefusals = (await auditEntries()).length
  return 'Recommended: Pending Approval. In the approval queue App A shows no Approve/Reject/Return buttons. ' +
    `Direct API calls (Swagger is off in Production): approve 409 "${approve.body.title}", return 409 "${ret.body.title}". Status still Pending Approval.`
})

await uat('UAT-30', async () => {
  await login(users.approver1)
  await openStaffApplication(state.appA)
  check((await staffAction('Approve', 'POST', '/approve')).status() === 400, 'Empty reason accepted')
  check((await fieldErrors('Reason for the decision')).includes('A reason is required.'), 'No "A reason is required."')
  check(await status() === 'Pending Approval', 'Status changed')
  await page.getByLabel('Reason for the decision').fill('Meets credit policy; recommended by officer.')
  await staffAction('Approve', 'POST', '/approve')
  await page.locator('.page-title .badge', { hasText: 'Approved' }).waitFor()
  check(await page.getByRole('region', { name: 'Actions' }).count() === 0, 'Actions still offered')
  await newestAuditEntry(['Approved', users.approver1, 'Meets credit policy'])
  await page.getByRole('link', { name: 'Approval queue' }).click()
  await queueRows()
  check(await page.locator(`a[href="/applications/${state.appA}"]`).count() === 0, 'App A still in the queue')
  await openStaffApplication(state.appA)
  check(await status() === 'Approved', 'approver1 cannot reopen App A')
  return 'Empty: "A reason is required.", unchanged. Then Approved with no actions; App A left the approval queue; ' +
    'approver1 can still open it read-only, and the audit trail shows approver1 with the reason.'
})

await uat('UAT-31', async () => {
  await login(users.officer1)
  await openStaffApplication(state.appB)
  await staffAction('Start review', 'POST', '/start-review')
  await page.locator('.page-title .badge', { hasText: 'Under Review' }).waitFor()
  await page.getByLabel('Recommend reject').check()
  await page.getByLabel('Comment for the approver').fill('Amount too high relative to revenue.')
  await staffAction('Recommend', 'POST', '/recommend')
  await page.locator('.page-title .badge', { hasText: 'Pending Approval' }).waitFor()
  await login(users.approver1)
  await openStaffApplication(state.appB)
  await page.getByLabel('Reason for the decision').fill('Exposure exceeds 100% of annual revenue.')
  await staffAction('Reject', 'POST', '/reject')
  await page.locator('.page-title .badge', { hasText: 'Rejected' }).waitFor()
  check(await page.getByRole('region', { name: 'Actions' }).count() === 0, 'Actions still offered')
  await newestAuditEntry(['Rejected', users.approver1, 'Exposure exceeds'])
  await page.getByRole('link', { name: 'Approval queue' }).click()
  await queueRows()
  check(await page.locator(`a[href="/applications/${state.appB}"]`).count() === 0, 'App B still in the queue')
  return 'Rejected with no further actions; App B left the approval queue; approver1 still sees it read-only with ' +
    'the entry "Rejected" by approver1 and the reason.'
})

// ===== 3.7 Audit trail (US-12) ===========================================================
await uat('UAT-32', async () => {
  await login(users.officer1)
  await page.goto('/review-queue?status=Approved')
  await page.locator(`a[href="/applications/${state.appA}"]`).click()
  const entries = await auditEntries()
  const expectedOldestFirst = ['Application created', 'Submitted by applicant', 'Review started', 'Information requested',
    'Resubmitted by applicant', 'Review started', 'Recommended: approve', 'Returned for review', 'Recommended: approve', 'Approved']
  const actual = [...entries].reverse().map((e) => expectedOldestFirst.find((label) => e.startsWith(label)) ?? e.slice(0, 30))
  check(JSON.stringify(actual) === JSON.stringify(expectedOldestFirst), `Order: ${actual.join(' → ')}`)
  check(entries.every((e) => /MYT/.test(e) && /@/.test(e) && /\((Applicant|Loan Officer|Approver)\)/.test(e)),
    'An entry lacks time, person or role')
  const statusChanges = await page.getByRole('list', { name: 'Audit trail' }).locator('li').evaluateAll((lis) =>
    lis.map((li) => li.querySelectorAll('.badge').length))
  check(statusChanges.slice(0, -1).every((n) => n === 2), 'An entry lacks from- or to-status')
  const controls = await page.getByRole('list', { name: 'Audit trail' }).locator('button, input, textarea, a').count()
  check(controls === 0, 'The audit trail has controls')
  await page.getByRole('heading', { name: 'Audit trail' }).scrollIntoViewIfNeeded()
  await page.evaluate(() => window.scrollBy(0, -80))
  await shot('07-staff-audit-trail')
  return `${entries.length} entries, newest first; oldest to newest: ${actual.join(' → ')}. Each shows person, role, ` +
    'MYT time and statuses; no edit or delete controls.'
})

await uat('UAT-33', async () => {
  check(state.entriesBeforeRefusals !== undefined, 'UAT-29 did not record the counts')
  check(state.entriesBeforeRefusals === state.entriesAfterRefusals,
    `${state.entriesBeforeRefusals} entries before, ${state.entriesAfterRefusals} after`)
  return `Audit trail had ${state.entriesBeforeRefusals} entries before the refused attempts in UAT-29 and ` +
    `${state.entriesAfterRefusals} after: no entry was created.`
})

await uat('UAT-40', async () => {
  await login(users.aminah)
  await openMyApplication(state.appA)
  const history = (await page.getByRole('list', { name: 'History' }).textContent())
  check(history.includes('Please upload your 2025 audited accounts.'), 'The information request is missing')
  const internal = ['Healthy cash flow', 'Please confirm the van quotation', 'Quotation verified.', 'Meets credit policy']
  check(!internal.some((t) => history.includes(t)), `Internal text shown: ${internal.filter((t) => history.includes(t))}`)
  await openMyApplication(state.appB)
  const pageText = await page.locator('section.application').textContent()
  check(pageText.includes('Your application was not approved. Please contact the bank for details.'), 'Rejection message missing')
  check(!pageText.includes('Amount too high') && !pageText.includes('Exposure exceeds'), 'Internal rejection text shown')
  return 'App A: status changes and "Please upload your 2025 audited accounts." shown; none of the four internal texts. ' +
    'App B: "Your application was not approved. Please contact the bank for details."; no internal text.'
})

// ===== 3.8 Dashboard (US-13) =============================================================
await uat('UAT-34', async () => {
  await login(users.officer1)
  await page.getByRole('link', { name: 'Dashboard' }).click()
  const readBars = () => page.getByRole('list', { name: 'Applications by status' }).getByRole('listitem').evaluateAll((lis) =>
    lis.map((li) => ({ name: li.querySelector('.bar-name').textContent.trim(), count: Number(li.querySelector('.bar-value').textContent) })))
  // All six statuses after Draft must be on the dashboard; comparing an empty list would prove nothing.
  const bars = await waitUntil(readBars, (b) => b.length === 6, 'The dashboard does not show the six statuses')
  await shot('08-dashboard')
  const labels = { Submitted: 'Submitted', 'Under Review': 'UnderReview', 'Info Requested': 'InfoRequested',
    'Pending Approval': 'PendingApproval', Approved: 'Approved', Rejected: 'Rejected' }
  check(!bars.some((b) => b.name === 'Draft'), 'Drafts are counted')
  const compared = []
  for (const bar of bars) {
    await page.goto(`/review-queue?status=${labels[bar.name]}`)
    await page.locator('nav.pager, p.card.muted').first().waitFor()
    const pager = await page.locator('nav.pager span').textContent().catch(() => '(0 applications)')
    const inQueue = Number(/\((\d+) applications\)/.exec(pager)?.[1] ?? 0)
    check(inQueue === bar.count, `${bar.name}: dashboard ${bar.count}, queue ${inQueue}`)
    compared.push(`${bar.name} ${bar.count}`)
  }
  return `Counts match the queue for every status: ${compared.join(', ')}. No Draft count.`
})

await uat('UAT-35', async () => {
  await page.getByRole('link', { name: 'Dashboard' }).click()
  const tile = (label) => page.locator('.stat-tile', { hasText: label }).locator('.stat-value').textContent()
  const total = await tile('Average total time')
  const bank = await tile('Average bank processing time')
  const decided = await tile('Decided applications')
  check(decided === '6', `Decided: ${decided}`)
  check(total === '4.0 days' && bank === '3.0 days', `Shown: ${total} / ${bank}`)
  return `6 decided. Average total time ${total}, average bank processing time ${bank} (one decimal).`
})

// ===== 3.9 Administration and access control =============================================
await uat('UAT-36', async () => {
  await login(users.admin)
  await page.getByRole('link', { name: 'Users' }).click()
  await page.getByLabel('Email').fill('officer2@loandesk.demo')
  await page.getByLabel('Temporary password').fill(OFFICER2_PASSWORD)
  check(await page.getByRole('checkbox', { name: 'Loan Officer' }).isChecked(), 'Loan Officer not selected')
  await clickAndWait(page.getByRole('button', { name: 'Create user' }), 'POST', '/api/admin/users')
  await page.getByText('officer2@loandesk.demo was created').waitFor()
  await shot('09-users')
  await login('officer2@loandesk.demo', OFFICER2_PASSWORD)
  const items = await menu()
  check(JSON.stringify(items) === JSON.stringify(['Review queue', 'Dashboard']), `Menu: ${items}`)
  return `officer2 created as Loan Officer, logged in; menu: ${items.join(', ')} (no Approval queue, no Users).`
})

await uat('UAT-37', async () => {
  await login(users.admin)
  await page.getByRole('link', { name: 'Users' }).click()
  await page.getByRole('button', { name: `Edit roles of ${users.officerapprover}` }).click()
  const row = page.locator('tr', { hasText: users.officerapprover })
  await row.getByLabel('Approver').uncheck()
  await clickAndWait(row.getByRole('button', { name: 'Save' }), 'PUT', '/roles')
  await page.getByText(`Roles of ${users.officerapprover} were updated`).waitFor()
  await login(users.officerapprover)
  const items = await menu()
  check(!items.includes('Approval queue'), `Menu: ${items}`)
  return `Approver role removed; officerapprover's menu is now: ${items.join(', ')}.`
})

await uat('UAT-38', async () => {
  await login(users.aminah)
  for (const address of ['/review-queue', '/dashboard', '/admin/users']) {
    await page.goto(address)
    await page.getByRole('heading', { name: 'Access denied' }).waitFor()
    check(await page.locator('table').count() === 0, `${address} shows data`)
  }
  return 'Review queue, Dashboard and Users addresses each show "Access denied" with no data.'
})

await uat('UAT-39', async () => {
  await login(users.officer1)
  await page.goto('/approval-queue')
  await page.getByRole('heading', { name: 'Access denied' }).waitFor()
  return 'officer1 typing the Approval queue address: "Access denied".'
})

// ----- report ----------------------------------------------------------------------------
await context?.close()
await browser.close()
const order = (id) => Number(id.slice(4))
results.sort((a, b) => order(a.id) - order(b.id))
const summary = {
  site: BASE, browser: process.env.UAT_CHANNEL ?? 'msedge', ranAtUtc: new Date().toISOString(), todayMyt,
  total: results.length, passed: results.filter((r) => r.result === 'Pass').length,
  failed: results.filter((r) => r.result === 'Fail').length, appA: state.appA, appB: state.appB, results,
}
const out = path.join(here, 'results')
await mkdir(out, { recursive: true })
const file = path.join(out, `uat-${summary.ranAtUtc.slice(0, 19).replace(/[:T]/g, '-')}.json`)
await writeFile(file, JSON.stringify(summary, null, 2))
console.log(`\n${summary.passed}/${summary.total} passed, ${summary.failed} failed. Results: ${file}`)
process.exitCode = summary.failed > 0 ? 1 : 0
