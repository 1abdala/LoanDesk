import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation } from 'react-router'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { homePathFor } from '../auth/roles'
import { FormField } from '../components/FormField'

interface LocationState {
  from?: string
  registered?: boolean
}

export function LoginPage() {
  const { session, notice, login } = useAuth()
  const state = (useLocation().state ?? {}) as LocationState

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  // Once logged in (now, or already), go back to the page that was asked for, or the start page.
  // This is the only redirect: a second navigate() after login() would race with it.
  if (session) return <Navigate to={state.from ?? homePathFor(session.roles)} replace />

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await login(email, password) // the new session re-renders this page, which redirects above
    } catch (e) {
      // 401 carries "Invalid email or password." for a wrong password, an unknown email
      // and a locked account alike, so the page never reveals which one it was (UAT-04).
      setError(e instanceof ApiError ? e.allMessages().join(' ') : 'Could not reach the server. Please try again.')
      setBusy(false)
    }
  }

  return (
    <section className="card narrow">
      <h1>Log in to LoanDesk</h1>
      {state.registered && <p className="notice success" role="status">Registration successful. Please log in.</p>}
      {notice && <p className="notice" role="status">{notice}</p>}
      {error && <p className="notice error" role="alert">{error}</p>}
      <form onSubmit={handleSubmit} noValidate>
        <FormField label="Email" type="email" autoComplete="username" required
          value={email} onChange={(e) => setEmail(e.target.value)} />
        <FormField label="Password" type="password" autoComplete="current-password" required
          value={password} onChange={(e) => setPassword(e.target.value)} />
        <button type="submit" disabled={busy}>{busy ? 'Logging in…' : 'Log in'}</button>
      </form>
      <p>New applicant? <Link to="/register">Register</Link></p>
    </section>
  )
}
