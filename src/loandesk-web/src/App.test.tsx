import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Role } from './api/types'
import { fakeApi, jsonResponse, mockFetch, renderApp, storeSession } from './test/helpers'

describe('route protection', () => {
  it('sends anonymous visitors to the login page', () => {
    renderApp('/review-queue')

    expect(screen.getByRole('heading', { name: 'Log in to LoanDesk' })).toBeInTheDocument()
  })

  it.each(['/review-queue', '/dashboard', '/admin/users'])('applicant typing %s sees Access denied (UAT-38)', (path) => {
    storeSession(['Applicant'])

    renderApp(path)

    expect(screen.getByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
  })

  it('loan officer typing the approval queue address sees Access denied (UAT-39)', () => {
    storeSession(['LoanOfficer'])

    renderApp('/approval-queue')

    expect(screen.getByRole('heading', { name: 'Access denied' })).toBeInTheDocument()
  })

  it.each<[Role[], string, string]>([
    [['Applicant'], '/my/applications', 'My applications'],
    [['LoanOfficer'], '/review-queue', 'Review queue'],
    [['Approver'], '/approval-queue', 'Approval queue'],
    [['Approver'], '/dashboard', 'Dashboard'],
    [['Admin'], '/admin/users', 'Users'],
  ])('%j can open %s', (roles, path, heading) => {
    storeSession(roles)

    renderApp(path)

    expect(screen.getByRole('heading', { level: 1, name: heading })).toBeInTheDocument()
  })

  it('shows the menu for the user\'s roles only', () => {
    storeSession(['Approver'], 'approver1@loandesk.demo')

    renderApp('/approval-queue')

    const menu = screen.getByRole('navigation', { name: 'Main menu' })
    expect(menu).toHaveTextContent('Approval queue')
    expect(menu).toHaveTextContent('Dashboard')
    expect(menu).not.toHaveTextContent('Review queue')
    expect(screen.getByText('approver1@loandesk.demo')).toBeInTheDocument()
  })

  it('shows a not-found page for unknown addresses', () => {
    storeSession(['Applicant'])

    renderApp('/no-such-page')

    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
  })
})

describe('login', () => {
  it('shows the API message for a wrong password and stays on the page (UAT-04)', async () => {
    mockFetch(() => jsonResponse(401, { title: 'Invalid email or password.' }))
    renderApp('/login')

    await userEvent.type(screen.getByLabelText('Email'), 'aminah@kedaimaju.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Log in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid email or password.')
    expect(screen.getByRole('heading', { name: 'Log in to LoanDesk' })).toBeInTheDocument()
  })

  it('opens the start page for the user\'s role after a successful login', async () => {
    // Each call gets its own answer: the review queue loads right after the login, and a
    // login body returned for it made the queue page crash whenever that load won the race.
    fakeApi({
      'POST /api/auth/login': () => jsonResponse(200, {
        accessToken: 'token', expiresAtUtc: new Date(Date.now() + 3_600_000).toISOString(),
        userId: 'u1', email: 'officer1@loandesk.demo', roles: ['LoanOfficer'],
      }),
      'GET /api/applications/review-queue': () => jsonResponse(200, {
        items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0,
      }),
    })
    renderApp('/login')

    await userEvent.type(screen.getByLabelText('Email'), 'officer1@loandesk.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'correct')
    await userEvent.click(screen.getByRole('button', { name: 'Log in' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Review queue' })).toBeInTheDocument()
  })

  it('returns to the page that was asked for before logging in', async () => {
    fakeApi({
      'POST /api/auth/login': () => jsonResponse(200, {
        accessToken: 'token', expiresAtUtc: new Date(Date.now() + 3_600_000).toISOString(),
        userId: 'u1', email: 'approver1@loandesk.demo', roles: ['Approver'],
      }),
      'GET /api/dashboard': () => jsonResponse(200, {
        countsByStatus: [], totalExcludingDrafts: 0, decidedCount: 0, averageTotalDays: null, averageBankProcessingDays: null,
      }),
    })
    renderApp('/dashboard')

    await userEvent.type(screen.getByLabelText('Email'), 'approver1@loandesk.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'correct')
    await userEvent.click(screen.getByRole('button', { name: 'Log in' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Dashboard' })).toBeInTheDocument()
  })

  it('ignores an expired stored session', () => {
    sessionStorage.setItem('loandesk.session', JSON.stringify({
      token: 'old', expiresAtUtc: new Date(Date.now() - 1000).toISOString(), userId: 'u1', email: 'x@y.demo', roles: ['Applicant'],
    }))

    renderApp('/my/applications')

    expect(screen.getByRole('heading', { name: 'Log in to LoanDesk' })).toBeInTheDocument()
  })

  it('logging out returns to the login page and forgets the session', async () => {
    storeSession(['Applicant'])
    renderApp('/my/applications')

    await userEvent.click(screen.getByRole('button', { name: 'Log out' }))

    expect(screen.getByRole('heading', { name: 'Log in to LoanDesk' })).toBeInTheDocument()
    expect(sessionStorage.getItem('loandesk.session')).toBeNull()
  })
})

describe('registration', () => {
  it('shows the duplicate-email message next to the email field (UAT-02)', async () => {
    mockFetch(() => jsonResponse(400, {
      title: 'One or more validation errors occurred.',
      errors: { Email: ['This email is already registered.'] },
    }))
    renderApp('/register')

    await userEvent.type(screen.getByLabelText('Email'), 'aminah@kedaimaju.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'Kedai#2026x')
    await userEvent.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByText('This email is already registered.')).toBeInTheDocument()
    expect(screen.getByLabelText('Email')).toHaveAttribute('aria-invalid', 'true')
  })

  it('shows every password rule the API reports (UAT-03)', async () => {
    mockFetch(() => jsonResponse(400, {
      title: 'One or more validation errors occurred.',
      errors: { Password: ['Passwords must be at least 8 characters.', 'Passwords must have at least one digit (\'0\'-\'9\').'] },
    }))
    renderApp('/register')

    await userEvent.type(screen.getByLabelText('Email'), 'new@kedaimaju.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'abc')
    await userEvent.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByText('Passwords must be at least 8 characters.')).toBeInTheDocument()
    expect(screen.getByText(/at least one digit/)).toBeInTheDocument()
  })

  it('goes to the login page with a confirmation after registering (UAT-01)', async () => {
    mockFetch(() => jsonResponse(201))
    renderApp('/register')

    await userEvent.type(screen.getByLabelText('Email'), 'tester.new@kedaimaju.demo')
    await userEvent.type(screen.getByLabelText('Password'), 'Kedai#2026x')
    await userEvent.click(screen.getByRole('button', { name: 'Register' }))

    expect(await screen.findByText('Registration successful. Please log in.')).toBeInTheDocument()
  })
})

describe('session expiry', () => {
  it('a 401 from the API logs the user out with an explanation', async () => {
    storeSession(['Applicant'])
    mockFetch(() => jsonResponse(401))
    const { apiRequest } = await import('./api/client')
    renderApp('/my/applications')

    await apiRequest('/api/my/applications').catch(() => undefined)

    expect(await screen.findByText('Your session has expired. Please log in again.')).toBeInTheDocument()
  })
})
