import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { apiRequest, setAccessToken, setUnauthorizedHandler } from '../api/client'
import type { LoginResponse, Role } from '../api/types'

export interface Session {
  token: string
  expiresAtUtc: string
  userId: string
  email: string
  roles: Role[]
}

export type LogoutReason = 'user' | 'expired'

interface AuthContextValue {
  session: Session | null
  /** Shown once on the login page, e.g. after the session expired. */
  notice: string | null
  login: (email: string, password: string) => Promise<Session>
  register: (email: string, password: string) => Promise<void>
  logout: (reason?: LogoutReason) => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

// sessionStorage, not localStorage: the token is gone when the browser tab is closed.
// Any script on the page can read either, so the real protection against token theft is
// preventing XSS (React escapes all output; no raw HTML is rendered anywhere).
const STORAGE_KEY = 'loandesk.session'
export const SESSION_EXPIRED_NOTICE = 'Your session has expired. Please log in again.'

function loadStoredSession(): Session | null {
  const stored = sessionStorage.getItem(STORAGE_KEY)
  if (!stored) return null
  const session = JSON.parse(stored) as Session
  return Date.parse(session.expiresAtUtc) > Date.now() ? session : null
}

export function AuthProvider({ children }: { children: ReactNode }) {
  // The token is set during the first render: child pages start loading data in their
  // effects, which run before this provider's effects.
  const [session, setSession] = useState<Session | null>(() => {
    const stored = loadStoredSession()
    setAccessToken(stored?.token ?? null)
    return stored
  })
  const [notice, setNotice] = useState<string | null>(null)

  const logout = useCallback((reason: LogoutReason = 'user') => {
    sessionStorage.removeItem(STORAGE_KEY)
    setAccessToken(null)
    setSession(null)
    setNotice(reason === 'expired' ? SESSION_EXPIRED_NOTICE : null)
  }, [])

  // A 401 on a logged-in request means the token expired or was rejected: end the session.
  useEffect(() => {
    setUnauthorizedHandler(() => logout('expired'))
    return () => setUnauthorizedHandler(null)
  }, [logout])

  const login = useCallback(async (email: string, password: string) => {
    const response = await apiRequest<LoginResponse>('/api/auth/login', { method: 'POST', body: { email, password } })
    const newSession: Session = {
      token: response.accessToken,
      expiresAtUtc: response.expiresAtUtc,
      userId: response.userId,
      email: response.email,
      roles: response.roles,
    }
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(newSession))
    setAccessToken(newSession.token)
    setNotice(null)
    setSession(newSession)
    return newSession
  }, [])

  const register = useCallback(async (email: string, password: string) => {
    await apiRequest<void>('/api/auth/register', { method: 'POST', body: { email, password } })
  }, [])

  // Log out when the token expires (60 minutes), even if no request is made.
  useEffect(() => {
    if (!session) return
    const remaining = Date.parse(session.expiresAtUtc) - Date.now()
    const timer = setTimeout(() => logout('expired'), Math.max(remaining, 0))
    return () => clearTimeout(timer)
  }, [session, logout])

  const value = useMemo(
    () => ({ session, notice, login, register, logout }),
    [session, notice, login, register, logout],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// oxlint-disable-next-line react/only-export-components -- the hook belongs with its provider
export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>.')
  return context
}
