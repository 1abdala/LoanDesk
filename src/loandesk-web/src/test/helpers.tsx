import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import type { Role } from '../api/types'
import { App } from '../App'
import { AuthProvider, type Session } from '../auth/AuthContext'

/** A logged-in session as the AuthProvider would have stored it. */
export function storeSession(roles: Role[], email = 'user@loandesk.demo'): Session {
  const session: Session = {
    token: 'test-token',
    expiresAtUtc: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    userId: 'user-1',
    email,
    roles,
  }
  sessionStorage.setItem('loandesk.session', JSON.stringify(session))
  return session
}

/** Renders the whole app at an address, as if typed into the browser. */
export function renderApp(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </MemoryRouter>,
  )
}

export function jsonResponse(status: number, body?: unknown): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
  })
}

/** Replaces fetch; each call is answered by the handler. */
export function mockFetch(handler: (url: string, init?: RequestInit) => Response) {
  const fn = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => handler(String(input), init))
  vi.stubGlobal('fetch', fn)
  return fn
}

type Route = (init?: RequestInit) => Response

/**
 * A fake API: answers by "METHOD /path". A call nobody expected fails the test loudly
 * instead of hanging, so missing setup is easy to spot.
 */
export function fakeApi(routes: Record<string, Route>) {
  return mockFetch((url, init) => {
    const key = `${init?.method ?? 'GET'} ${url}`
    const route = routes[key]
    if (!route) throw new Error(`Unexpected API call: ${key}`)
    return route(init)
  })
}
