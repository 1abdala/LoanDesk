import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { homePathFor } from '../auth/roles'
import { FormField } from '../components/FormField'

/** US-01: self-registration creates an Applicant account. Staff accounts are created by an Admin. */
export function RegisterPage() {
  const { session, register } = useAuth()
  const navigate = useNavigate()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  if (session) return <Navigate to={homePathFor(session.roles)} replace />

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await register(email, password)
      navigate('/login', { state: { registered: true } })
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))
      setBusy(false)
    }
  }

  // Messages for the two fields are shown next to them; anything else at the top.
  const general = error
    ? Object.entries(error.fieldErrors)
        .filter(([field]) => !['email', 'password'].includes(field.toLowerCase()))
        .flatMap(([, messages]) => messages)
    : []
  if (error && Object.keys(error.fieldErrors).length === 0) general.push(error.message)

  return (
    <section className="card narrow">
      <h1>Register as an applicant</h1>
      {general.length > 0 && <div className="notice error" role="alert">{general.join(' ')}</div>}
      <form onSubmit={handleSubmit} noValidate>
        <FormField label="Email" type="email" autoComplete="username" required
          value={email} onChange={(e) => setEmail(e.target.value)}
          errors={error?.errorsFor('Email')} />
        <FormField label="Password" type="password" autoComplete="new-password" required
          hint="At least 8 characters, with upper and lower case letters, a digit and a symbol."
          value={password} onChange={(e) => setPassword(e.target.value)}
          errors={error?.errorsFor('Password')} />
        <button type="submit" disabled={busy}>{busy ? 'Registering…' : 'Register'}</button>
      </form>
      <p>Already registered? <Link to="/login">Log in</Link></p>
    </section>
  )
}
