import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import { applicantApi } from '../../api/applicant'
import { ApiError } from '../../api/client'
import type { ApplicantTimelineEntry, LoanApplication } from '../../api/types'
import { DetailsView } from '../../components/DetailsView'
import { ErrorList } from '../../components/ErrorList'
import { StatusBadge } from '../../components/StatusBadge'
import { useLoad } from '../../hooks/useLoad'
import { NotFoundPage } from '../NotFoundPage'
import { ApplicantTimeline } from './ApplicantTimeline'
import { DetailsForm } from './DetailsForm'
import { DocumentsSection } from './DocumentsSection'
import { toDetails, toFormValues } from './formValues'

/** One application: details, documents, submit or resubmit, and the history (US-02 - US-06). */
export function ApplicationPage() {
  const { id = '' } = useParams()
  const notice = (useLocation().state as { notice?: string } | null)?.notice
  const application = useLoad((signal) => applicantApi.get(id, signal), id)
  const timeline = useLoad((signal) => applicantApi.timeline(id, signal), id)

  if (application.error?.status === 404) return <NotFoundPage title="Application not found" />
  if (application.error) return <ErrorList error={application.error} />
  if (!application.data) return <p className="muted">Loading…</p>

  const reload = () => {
    application.reload()
    timeline.reload()
  }

  return (
    // Keyed by status: after a submission the form starts again from the saved data,
    // while an upload (same status) keeps what the user has typed.
    <ApplicationDetail key={`${application.data.id}:${application.data.status}`}
      application={application.data} timeline={timeline.data ?? []} notice={notice} onChanged={reload} />
  )
}

interface DetailProps {
  application: LoanApplication
  timeline: ApplicantTimelineEntry[]
  notice?: string
  onChanged: () => void
}

function ApplicationDetail({ application, timeline, notice, onChanged }: DetailProps) {
  const [values, setValues] = useState(() => toFormValues(application))
  const [comment, setComment] = useState('')
  const [error, setError] = useState<ApiError | null>(null)
  const [message, setMessage] = useState<string | null>(notice ?? null)
  const [busy, setBusy] = useState(false)
  const isResubmission = application.status === 'InfoRequested'

  const act = async (action: () => Promise<unknown>, success: string) => {
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      await action()
      setMessage(success)
      onChanged()
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))
    } finally {
      setBusy(false)
    }
  }

  const save = () => act(() => applicantApi.saveDraft(application.id, toDetails(values)), 'Draft saved.')

  // What is on the screen is saved first, so the checks run on exactly what the user sees.
  const submit = () => act(async () => {
    await applicantApi.saveDraft(application.id, toDetails(values))
    await applicantApi.submit(application.id, isResubmission ? comment : undefined)
  }, isResubmission ? 'Application resubmitted.' : 'Application submitted.')

  const submitErrors = error?.errorsFor('Application') ?? []

  return (
    <section className="application">
      <p><Link to="/my/applications">← My applications</Link></p>
      <div className="page-title">
        <h1>{application.companyName ?? 'New application'}</h1>
        <StatusBadge status={application.status} />
      </div>
      <p className="muted small">Application number: <code>{application.id}</code></p>

      {application.messageFromBank && (
        <div className={`notice ${application.status === 'Rejected' ? 'error' : 'info'}`} role="status">
          <strong>Message from the bank</strong>
          <p>{application.messageFromBank}</p>
        </div>
      )}
      {message && <p className="notice success" role="status">{message}</p>}
      {submitErrors.length > 0 && (
        <div className="notice error" role="alert">
          <strong>The application cannot be submitted yet:</strong>
          <ul>{submitErrors.map((m) => <li key={m}>{m}</li>)}</ul>
        </div>
      )}
      {error && submitErrors.length === 0 && Object.keys(error.fieldErrors).length > 0 && (
        <p className="notice error" role="alert">Please correct the highlighted fields.</p>
      )}
      {error && Object.keys(error.fieldErrors).length === 0 && <ErrorList error={error} />}

      <div className="card">
        {application.canEdit ? (
          <DetailsForm values={values} error={error}
            onChange={(field, value) => setValues((v) => ({ ...v, [field]: value }))} />
        ) : (
          <DetailsView details={application} />
        )}
        {application.canEdit && (
          <div className="actions">
            <button type="button" className="secondary" disabled={busy} onClick={save}>Save draft</button>
          </div>
        )}
      </div>

      <DocumentsSection application={application} onChanged={onChanged} />

      {application.canSubmit && (
        <section className="card">
          <h2>{isResubmission ? 'Send the application back to the bank' : 'Submit the application'}</h2>
          {isResubmission && (
            <div className="field">
              <label htmlFor="resubmit-comment">Your reply to the bank (optional)</label>
              <textarea id="resubmit-comment" rows={2} maxLength={2000} value={comment}
                onChange={(e) => setComment(e.target.value)} />
            </div>
          )}
          <p className="hint">After submitting you can no longer change the application unless the bank asks for more information.</p>
          <button type="button" disabled={busy} onClick={submit}>{isResubmission ? 'Resubmit' : 'Submit'}</button>
        </section>
      )}

      <ApplicantTimeline entries={timeline} />
    </section>
  )
}
