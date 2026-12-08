import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { adminApi } from '../../api/staff'
import type { Role, UserSummary } from '../../api/types'
import { useAuth } from '../../auth/AuthContext'
import { ROLE_LABELS } from '../../auth/roles'
import { ErrorList } from '../../components/ErrorList'
import { FormField } from '../../components/FormField'
import { useLoad } from '../../hooks/useLoad'

const ALL_ROLES: Role[] = ['Applicant', 'LoanOfficer', 'Approver', 'Admin']
const toError = (e: unknown) => (e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))

/** US-14: create staff accounts and change roles. Role changes apply at the user's next login. */
export function UsersPage() {
  const users = useLoad((signal) => adminApi.users(signal), 'users')
  const [message, setMessage] = useState<string | null>(null)

  const done = (text: string) => {
    setMessage(text)
    users.reload()
  }

  return (
    <section>
      <h1>Users</h1>
      {message && <p className="notice success" role="status">{message}</p>}
      <CreateUserForm onCreated={(email) => done(`${email} was created. Give them the temporary password separately.`)} />
      <ErrorList error={users.error} />
      {users.data && (
        <table>
          <thead><tr><th>Email</th><th>Roles</th><th /></tr></thead>
          <tbody>
            {users.data.map((u) => <UserRow key={u.userId} user={u}
              onSaved={(email) => done(`Roles of ${email} were updated. They apply at that user's next login.`)} />)}
          </tbody>
        </table>
      )}
    </section>
  )
}

function RoleChoices({ value, onChange, name }: { value: Role[]; onChange: (roles: Role[]) => void; name: string }) {
  return (
    <fieldset className="choice inline">
      <legend className="visually-hidden">Roles for {name}</legend>
      {ALL_ROLES.map((role) => (
        <label key={role}>
          <input type="checkbox" checked={value.includes(role)}
            onChange={(e) => onChange(e.target.checked ? [...value, role] : value.filter((r) => r !== role))} />
          {ROLE_LABELS[role]}
        </label>
      ))}
    </fieldset>
  )
}

function CreateUserForm({ onCreated }: { onCreated: (email: string) => void }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [roles, setRoles] = useState<Role[]>(['LoanOfficer'])
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const created = await adminApi.createUser(email, password, roles)
      setEmail('')
      setPassword('')
      onCreated(created.email)
    } catch (e) {
      setError(toError(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="card" onSubmit={submit} noValidate aria-label="Create user">
      <h2>Create a staff account</h2>
      <div className="grid-2">
        <FormField label="Email" type="email" value={email} onChange={(e) => setEmail(e.target.value)}
          errors={error?.errorsFor('Email')} />
        <FormField label="Temporary password" type="password" autoComplete="new-password" value={password}
          onChange={(e) => setPassword(e.target.value)}
          errors={[...(error?.errorsFor('TemporaryPassword') ?? []), ...(error?.errorsFor('Password') ?? [])]} />
      </div>
      <RoleChoices value={roles} onChange={setRoles} name="the new user" />
      {error?.errorsFor('Roles').map((m) => <p key={m} className="field-errors">{m}</p>)}
      <div className="actions"><button type="submit" disabled={busy}>Create user</button></div>
    </form>
  )
}

function UserRow({ user, onSaved }: { user: UserSummary; onSaved: (email: string) => void }) {
  const { session } = useAuth()
  const [editing, setEditing] = useState(false)
  const [roles, setRoles] = useState<Role[]>(user.roles)
  const [error, setError] = useState<ApiError | null>(null)

  const save = async () => {
    setError(null)
    try {
      await adminApi.updateRoles(user.userId, roles)
      setEditing(false)
      onSaved(user.email)
    } catch (e) {
      setError(toError(e)) // e.g. 409 when an admin removes their own Admin role
    }
  }

  return (
    <tr>
      <td>{user.email}{user.userId === session?.userId && <span className="muted"> (you)</span>}</td>
      <td>
        {editing ? <RoleChoices value={roles} onChange={setRoles} name={user.email} />
          : user.roles.map((r) => ROLE_LABELS[r]).join(', ') || '–'}
        {error && <ErrorList error={error} />}
      </td>
      <td className="row-actions">
        {editing ? (
          <>
            <button type="button" className="link" onClick={save}>Save</button>
            <button type="button" className="link" onClick={() => { setEditing(false); setRoles(user.roles); setError(null) }}>Cancel</button>
          </>
        ) : (
          <button type="button" className="link" aria-label={`Edit roles of ${user.email}`} onClick={() => setEditing(true)}>Edit roles</button>
        )}
      </td>
    </tr>
  )
}
