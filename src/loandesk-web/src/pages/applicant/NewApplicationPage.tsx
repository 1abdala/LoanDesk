import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { applicantApi } from '../../api/applicant'
import { ApiError } from '../../api/client'
import { ErrorList } from '../../components/ErrorList'
import { DetailsForm } from './DetailsForm'
import { toDetails, toFormValues } from './formValues'

/** US-02: start a draft. Every field is optional until submission. */
export function NewApplicationPage() {
  const navigate = useNavigate()
  const [values, setValues] = useState(() => toFormValues(null))
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  const handleSave = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    try {
      const created = await applicantApi.createDraft(toDetails(values))
      navigate(`/my/applications/${created.id}`, { state: { notice: 'Draft saved. You can now upload documents.' } })
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))
      setBusy(false)
    }
  }

  return (
    <section>
      <h1>New application</h1>
      <form className="card" onSubmit={handleSave} noValidate>
        {error && <ErrorList error={new ApiError(error.status, 'Please correct the highlighted fields.')} />}
        <DetailsForm values={values} error={error} onChange={(field, value) => setValues((v) => ({ ...v, [field]: value }))} />
        <div className="actions">
          <button type="submit" disabled={busy}>{busy ? 'Saving…' : 'Save draft'}</button>
        </div>
      </form>
    </section>
  )
}
