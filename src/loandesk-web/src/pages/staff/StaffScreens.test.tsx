import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Role } from '../../api/types'
import { APP_ID, pendingTimeline, queueItem, staffApplication } from '../../test/data'
import { fakeApi, jsonResponse, renderApp, storeSession } from '../../test/helpers'

const app = `/api/applications/${APP_ID}`
const page = (items: unknown[], extra = {}) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1, ...extra })

function asStaff(roles: Role[], userId = 'user-1') {
  const session = storeSession(roles)
  sessionStorage.setItem('loandesk.session', JSON.stringify({ ...session, userId }))
}

describe('Review queue (US-07)', () => {
  it('sends the filters to the API and keeps them in the address (UAT-21)', async () => {
    asStaff(['LoanOfficer'])
    const api = fakeApi({
      'GET /api/applications/review-queue': () => jsonResponse(200, page([queueItem(), queueItem({ id: 'b', companyName: 'Teknik Sinar Sdn Bhd', status: 'UnderReview' })])),
      'GET /api/applications/review-queue?status=Submitted&minAmount=100000&maxAmount=200000': () => jsonResponse(200, page([queueItem()])),
    })
    renderApp('/review-queue')
    expect(await screen.findByText('Teknik Sinar Sdn Bhd')).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Submitted')
    await userEvent.type(screen.getByLabelText('Amount from (RM)'), '100000')
    await userEvent.type(screen.getByLabelText('Amount to (RM)'), '200000')
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }))

    expect(await screen.findByText('Page 1 of 1 (1 applications)')).toBeInTheDocument()
    expect(screen.queryByText('Teknik Sinar Sdn Bhd')).not.toBeInTheDocument()
    expect(api).toHaveBeenLastCalledWith('/api/applications/review-queue?status=Submitted&minAmount=100000&maxAmount=200000', expect.anything())
  })

  it('pages through the queue', async () => {
    asStaff(['LoanOfficer'])
    fakeApi({
      'GET /api/applications/review-queue': () => jsonResponse(200, page([queueItem()], { totalCount: 25, totalPages: 2 })),
      'GET /api/applications/review-queue?page=2': () => jsonResponse(200, page([queueItem({ id: 'z', companyName: 'Page Two Sdn Bhd' })], { page: 2, totalCount: 25, totalPages: 2 })),
    })
    renderApp('/review-queue')

    await userEvent.click(await screen.findByRole('button', { name: 'Next' }))

    expect(await screen.findByText('Page Two Sdn Bhd')).toBeInTheDocument()
    expect(screen.getByText('Page 2 of 2 (25 applications)')).toBeInTheDocument()
  })

  it('shows the API message for an invalid filter', async () => {
    asStaff(['LoanOfficer'])
    fakeApi({
      'GET /api/applications/review-queue?minAmount=5&maxAmount=1': () => jsonResponse(400, {
        title: 'One or more validation errors occurred.', errors: { MinAmount: ['MinAmount must not be greater than MaxAmount.'] },
      }),
    })
    renderApp('/review-queue?minAmount=5&maxAmount=1')

    expect(await screen.findByText('MinAmount must not be greater than MaxAmount.')).toBeInTheDocument()
  })
})

describe('Approval queue (US-10)', () => {
  it('lists applications with the officer\'s recommendation (UAT-27)', async () => {
    asStaff(['Approver'])
    fakeApi({
      'GET /api/applications/approval-queue': () => jsonResponse(200, page([queueItem({ status: 'PendingApproval', recommendation: 'Approve' })])),
    })
    renderApp('/approval-queue')

    const row = (await screen.findByRole('link', { name: 'Kedai Maju Sdn Bhd' })).closest('tr')!
    expect(row).toHaveTextContent('Pending Approval')
    expect(row).toHaveTextContent('Approve')
  })
})

describe('Officer actions (US-07 - US-09)', () => {
  it('offers only Start review before the review has started (UAT-24) and starts it (UAT-22)', async () => {
    asStaff(['LoanOfficer'])
    let timelineCalls = 0
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, staffApplication()),
      [`GET ${app}/timeline`]: () => { timelineCalls++; return jsonResponse(200, pendingTimeline.slice(2)) },
      [`POST ${app}/start-review`]: () => jsonResponse(200, staffApplication({ status: 'UnderReview', availableActions: ['RequestInfo', 'Recommend'], version: 3 })),
    })
    renderApp(`/applications/${APP_ID}`)

    const actions = await screen.findByRole('region', { name: 'Actions' })
    expect(within(actions).queryByRole('button', { name: 'Request information' })).not.toBeInTheDocument()
    await userEvent.click(within(actions).getByRole('button', { name: 'Start review' }))

    expect(await screen.findByText('Review started.')).toBeInTheDocument()
    expect(screen.getAllByText('Under Review')[0]).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Request information' })).toBeInTheDocument()
    expect(timelineCalls).toBe(2) // the audit trail is refreshed after the action
  })

  it('shows "A comment is required." next to the field and keeps the status (UAT-23)', async () => {
    asStaff(['LoanOfficer'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, staffApplication({ status: 'UnderReview', availableActions: ['RequestInfo', 'Recommend'] })),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline.slice(1)),
      [`POST ${app}/request-info`]: () => jsonResponse(400, { title: 'One or more validation errors occurred.', errors: { Comment: ['A comment is required.'] } }),
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.click(await screen.findByRole('button', { name: 'Request information' }))

    expect(await screen.findByText('A comment is required.')).toBeInTheDocument()
    expect(screen.getByLabelText('Comment to the applicant')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getAllByText('Under Review')[0]).toBeInTheDocument()
  })

  it('needs a choice and a comment to recommend (UAT-26)', async () => {
    asStaff(['LoanOfficer'])
    const api = fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, staffApplication({ status: 'UnderReview', availableActions: ['RequestInfo', 'Recommend'] })),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline.slice(1)),
      [`POST ${app}/recommend`]: (init) => JSON.parse(String(init?.body)).recommendation === null
        ? jsonResponse(400, { title: 'x', errors: { Recommendation: ['Choose Approve or Reject.'], Comment: ['A comment is required.'] } })
        : jsonResponse(200, staffApplication({ status: 'PendingApproval', recommendation: 'Approve', availableActions: [] })),
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.click(await screen.findByRole('button', { name: 'Recommend' }))
    expect(await screen.findByText('Choose Approve or Reject.')).toBeInTheDocument()

    await userEvent.click(screen.getByLabelText('Recommend approve'))
    await userEvent.type(screen.getByLabelText('Comment for the approver'), 'Healthy cash flow, 3 years of trading history.')
    await userEvent.click(screen.getByRole('button', { name: 'Recommend' }))

    expect(await screen.findByText('Recommendation sent for approval.')).toBeInTheDocument()
    const body = JSON.parse(String(api.mock.calls.at(-2)![1]!.body))
    expect(body).toEqual({ recommendation: 'Approve', comment: 'Healthy cash flow, 3 years of trading history.' })
  })
})

describe('Approver (US-10, US-11, A-04)', () => {
  const pending = staffApplication({
    status: 'PendingApproval', recommendation: 'Approve', recommendedByUserId: 'o1',
    availableActions: ['Approve', 'Reject', 'ReturnForReview'],
  })

  it('shows the recommendation, read-only details and only the approver actions (UAT-27)', async () => {
    asStaff(['Approver'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, pending),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline),
    })
    renderApp(`/applications/${APP_ID}`)

    const recommendation = (await screen.findByText("Officer's recommendation: Approve")).closest('.notice')!
    expect(recommendation).toHaveTextContent('Healthy cash flow, 3 years of trading history.')
    const actions = screen.getByRole('region', { name: 'Actions' })
    expect(within(actions).getAllByRole('button').map((b) => b.textContent)).toEqual(['Approve', 'Reject', 'Return for review'])
    expect(screen.queryByRole('textbox', { name: 'Company name' })).not.toBeInTheDocument()
  })

  it('the recommender sees no approver actions (UAT-29)', async () => {
    asStaff(['LoanOfficer', 'Approver'], 'o1')
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, { ...pending, availableActions: [] }),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline),
    })
    renderApp(`/applications/${APP_ID}`)

    expect(await screen.findByText("Officer's recommendation: Approve")).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Actions' })).not.toBeInTheDocument()
  })

  it('shows "A reason is required." for an empty reason (UAT-30 step 2)', async () => {
    asStaff(['Approver'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, pending),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline),
      [`POST ${app}/approve`]: () => jsonResponse(400, { title: 'x', errors: { Reason: ['A reason is required.'] } }),
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.click(await screen.findByRole('button', { name: 'Approve' }))

    expect(await screen.findByText('A reason is required.')).toBeInTheDocument()
  })

  it('shows a refusal from the server, e.g. the four-eyes rule', async () => {
    asStaff(['Approver'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, pending),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline),
      [`POST ${app}/approve`]: () => jsonResponse(409, { title: 'The user who recommended an application cannot make the final decision.' }),
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.type(await screen.findByLabelText('Reason for the decision'), 'Test')
    await userEvent.click(screen.getByRole('button', { name: 'Approve' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('cannot make the final decision')
  })

  it('after approving, shows the result read-only and refreshes the audit trail (UAT-30)', async () => {
    asStaff(['Approver'])
    let decided = false
    const api = fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, pending),
      [`GET ${app}/timeline`]: () => jsonResponse(200, decided
        ? [{ ...pendingTimeline[0], id: 'e4', action: 'Approve', fromStatus: 'PendingApproval', toStatus: 'Approved', userEmail: 'approver1@loandesk.demo', userRole: 'Approver', recommendation: null, comment: 'Meets credit policy; recommended by officer.' }, ...pendingTimeline]
        : pendingTimeline),
      [`POST ${app}/approve`]: () => { decided = true; return jsonResponse(200, { ...pending, status: 'Approved', availableActions: [] }) },
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.type(await screen.findByLabelText('Reason for the decision'), 'Meets credit policy; recommended by officer.')
    await userEvent.click(screen.getByRole('button', { name: 'Approve' }))

    expect(await screen.findByText('Application approved.')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Actions' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Download financial-statement.pdf' })).toBeInTheDocument()
    const entries = within(screen.getByRole('list', { name: 'Audit trail' }))
    expect((await entries.findAllByRole('listitem'))[0]).toHaveTextContent('approver1@loandesk.demo (Approver)')
    expect(JSON.parse(String(api.mock.calls.find(([, i]) => i?.method === 'POST')![1]!.body))).toEqual({ reason: 'Meets credit policy; recommended by officer.' })
  })

  it('after returning for review, does not load what the approver may no longer see (UAT-28)', async () => {
    asStaff(['Approver'])
    let timelineCalls = 0
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, pending),
      [`GET ${app}/timeline`]: () => { timelineCalls++; return jsonResponse(200, pendingTimeline) },
      [`POST ${app}/return-for-review`]: () => jsonResponse(200, { ...pending, status: 'UnderReview', recommendation: null, availableActions: [] }),
    })
    renderApp(`/applications/${APP_ID}`)

    await userEvent.type(await screen.findByLabelText('Comment to the loan officer'), 'Please confirm the van quotation is attached.')
    await userEvent.click(screen.getByRole('button', { name: 'Return for review' }))

    expect(await screen.findByText(/Returned to the loan officer\. It has left your approval queue\./)).toBeInTheDocument()
    expect(screen.queryByText('Audit trail')).not.toBeInTheDocument()
    expect(timelineCalls).toBe(1)
  })
})

describe('Audit trail (US-12)', () => {
  it('shows each entry newest first with person, role, MYT time, statuses and comment (UAT-32)', async () => {
    asStaff(['LoanOfficer'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(200, staffApplication({ status: 'PendingApproval', recommendation: 'Approve', availableActions: [] })),
      [`GET ${app}/timeline`]: () => jsonResponse(200, pendingTimeline),
    })
    renderApp(`/applications/${APP_ID}`)

    const entries = within(await screen.findByRole('list', { name: 'Audit trail' })).getAllByRole('listitem')
    expect(entries).toHaveLength(3)
    expect(entries[0]).toHaveTextContent('Recommended: approve')
    expect(entries[0]).toHaveTextContent('Under Review→Pending Approval')
    expect(entries[0]).toHaveTextContent('officer1@loandesk.demo (Loan Officer)')
    expect(entries[0]).toHaveTextContent('Healthy cash flow')
    expect(entries[1]).toHaveTextContent('7 Dec 2026, 11:15 MYT')
    expect(entries[2]).toHaveTextContent('aminah@kedaimaju.demo (Applicant)')
  })

  it('an application the user may not see shows "Application not found"', async () => {
    asStaff(['Approver'])
    fakeApi({
      [`GET ${app}`]: () => jsonResponse(404, { title: 'Application not found.' }),
      [`GET ${app}/timeline`]: () => jsonResponse(404, { title: 'Application not found.' }),
    })
    renderApp(`/applications/${APP_ID}`)

    expect(await screen.findByRole('heading', { name: 'Application not found' })).toBeInTheDocument()
  })
})

describe('Dashboard (US-13)', () => {
  const dashboard = {
    countsByStatus: [
      { status: 'Submitted', count: 1 }, { status: 'UnderReview', count: 1 }, { status: 'InfoRequested', count: 1 },
      { status: 'PendingApproval', count: 2 }, { status: 'Approved', count: 2 }, { status: 'Rejected', count: 2 },
    ],
    totalExcludingDrafts: 9, decidedCount: 4, averageTotalDays: 6, averageBankProcessingDays: 4.5,
  }

  it('shows both averages with one decimal and the counts per status (UAT-34, UAT-35)', async () => {
    asStaff(['LoanOfficer'])
    fakeApi({ 'GET /api/dashboard': () => jsonResponse(200, dashboard) })
    renderApp('/dashboard')

    expect(await screen.findByText('6.0 days')).toBeInTheDocument()
    expect(screen.getByText('4.5 days')).toBeInTheDocument()
    const rows = within(screen.getByRole('list', { name: 'Applications by status' })).getAllByRole('listitem')
    expect(rows.map((r) => r.textContent)).toEqual([
      'Submitted1', 'Under Review1', 'Info Requested1', 'Pending Approval2', 'Approved2', 'Rejected2',
    ])
    expect(screen.getByRole('link', { name: 'Pending Approval' })).toHaveAttribute('href', '/review-queue?status=PendingApproval')
  })

  it('shows a dash when nothing is decided yet (US-13 #3)', async () => {
    asStaff(['Approver'])
    fakeApi({ 'GET /api/dashboard': () => jsonResponse(200, { ...dashboard, decidedCount: 0, averageTotalDays: null, averageBankProcessingDays: null }) })
    renderApp('/dashboard')

    const tile = (await screen.findByText('Average total time')).closest('.stat-tile')!
    expect(tile).toHaveTextContent('–')
    expect(screen.queryByRole('link', { name: 'Pending Approval' })).not.toBeInTheDocument() // approvers have no review queue
  })
})

describe('Users (US-14)', () => {
  const users = [
    { userId: 'admin-id', email: 'admin@loandesk.demo', roles: ['Admin'] },
    { userId: 'oa-id', email: 'officerapprover@loandesk.demo', roles: ['Approver', 'LoanOfficer'] },
  ]

  it('creates a staff account with the chosen roles (UAT-36)', async () => {
    asStaff(['Admin'], 'admin-id')
    const api = fakeApi({
      'GET /api/admin/users': () => jsonResponse(200, users),
      'POST /api/admin/users': () => jsonResponse(201, { userId: 'o2', email: 'officer2@loandesk.demo', roles: ['LoanOfficer'] }),
    })
    renderApp('/admin/users')

    await userEvent.type(await screen.findByLabelText('Email'), 'officer2@loandesk.demo')
    await userEvent.type(screen.getByLabelText('Temporary password'), 'Officer#2026x')
    await userEvent.click(screen.getByRole('button', { name: 'Create user' }))

    expect(await screen.findByText(/officer2@loandesk.demo was created/)).toBeInTheDocument()
    const body = JSON.parse(String(api.mock.calls.find(([, i]) => i?.method === 'POST')![1]!.body))
    expect(body).toEqual({ email: 'officer2@loandesk.demo', temporaryPassword: 'Officer#2026x', roles: ['LoanOfficer'] })
  })

  it('removes a role (UAT-37)', async () => {
    asStaff(['Admin'], 'admin-id')
    const api = fakeApi({
      'GET /api/admin/users': () => jsonResponse(200, users),
      'PUT /api/admin/users/oa-id/roles': () => jsonResponse(200, { ...users[1], roles: ['LoanOfficer'] }),
    })
    renderApp('/admin/users')

    await userEvent.click(await screen.findByRole('button', { name: 'Edit roles of officerapprover@loandesk.demo' }))
    const row = screen.getByText('officerapprover@loandesk.demo').closest('tr')!
    await userEvent.click(within(row).getByLabelText('Approver'))
    await userEvent.click(within(row).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(/apply at that user's next login/)).toBeInTheDocument()
    expect(JSON.parse(String(api.mock.calls.find(([, i]) => i?.method === 'PUT')![1]!.body))).toEqual({ roles: ['LoanOfficer'] })
  })

  it('shows the refusal when an admin removes their own Admin role', async () => {
    asStaff(['Admin'], 'admin-id')
    fakeApi({
      'GET /api/admin/users': () => jsonResponse(200, users),
      'PUT /api/admin/users/admin-id/roles': () => jsonResponse(409, { title: 'You cannot remove the Admin role from your own account.' }),
    })
    renderApp('/admin/users')

    await userEvent.click(await screen.findByRole('button', { name: 'Edit roles of admin@loandesk.demo' }))
    const row = screen.getByText('admin@loandesk.demo').closest('tr')!
    expect(row).toHaveTextContent('(you)')
    await userEvent.click(within(row).getByLabelText('Admin'))
    await userEvent.click(within(row).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('You cannot remove the Admin role from your own account.')).toBeInTheDocument()
  })
})
