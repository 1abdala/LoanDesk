import { useId, useState } from 'react'
import { ApiError } from '../../api/client'
import { staffApi } from '../../api/staff'
import type { LoanAction, Recommendation, StaffApplication } from '../../api/types'
import { ErrorList } from '../../components/ErrorList'

interface Props {
  application: StaffApplication
  onDone: (updated: StaffApplication, message: string) => void
}

/**
 * The buttons come from the API's availableActions, which already combine the state
 * machine, this user's roles and the four-eyes rule (A-04). The page never works out
 * by itself what is allowed, so it cannot offer an action the server would refuse.
 */
export function ActionsPanel({ application, onDone }: Props) {
  const has = (action: LoanAction) => application.availableActions.includes(action)
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  const run = async (call: () => Promise<StaffApplication>, message: string) => {
    setBusy(true)
    setError(null)
    try {
      onDone(await call(), message)
    } catch (e) {
      setError(e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.'))
    } finally {
      setBusy(false)
    }
  }

  if (application.availableActions.length === 0) return null
  const id = application.id
  const conflict = error && Object.keys(error.fieldErrors).length === 0 ? error : null

  return (
    <section className="card actions-panel" aria-label="Actions">
      <h2>Actions</h2>
      {conflict && <ErrorList error={conflict} />}

      {has('StartReview') && (
        <button type="button" disabled={busy} onClick={() => run(() => staffApi.startReview(id), 'Review started.')}>
          Start review
        </button>
      )}

      {has('RequestInfo') && (
        <TextAction label="Comment to the applicant" button="Request information" field="Comment" error={error} busy={busy}
          onRun={(text) => run(() => staffApi.requestInfo(id, text), 'Information requested from the applicant.')} />
      )}

      {has('Recommend') && <RecommendAction busy={busy} error={error}
        onRun={(rec, text) => run(() => staffApi.recommend(id, rec, text), 'Recommendation sent for approval.')} />}

      {(has('Approve') || has('Reject')) && (
        <DecisionAction busy={busy} error={error}
          onApprove={has('Approve') ? (text) => run(() => staffApi.approve(id, text), 'Application approved.') : undefined}
          onReject={has('Reject') ? (text) => run(() => staffApi.reject(id, text), 'Application rejected.') : undefined} />
      )}

      {has('ReturnForReview') && (
        <TextAction label="Comment to the loan officer" button="Return for review" field="Comment" error={error} busy={busy}
          secondary onRun={(text) => run(() => staffApi.returnForReview(id, text), 'Returned to the loan officer.')} />
      )}
    </section>
  )
}

interface TextProps {
  label: string
  value: string
  onChange: (value: string) => void
  errors: string[]
}

function TextArea({ label, value, onChange, errors }: TextProps) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <textarea id={id} rows={2} maxLength={2000} value={value} aria-invalid={errors.length > 0}
        onChange={(e) => onChange(e.target.value)} />
      {errors.map((m) => <p key={m} className="field-errors">{m}</p>)}
    </div>
  )
}

interface TextActionProps {
  label: string
  button: string
  field: 'Comment' | 'Reason'
  error: ApiError | null
  busy: boolean
  secondary?: boolean
  onRun: (text: string) => void
}

/** One action with a required text. An empty text is sent as is, so the API's message is shown (UAT-23, UAT-28). */
function TextAction({ label, button, field, error, busy, secondary, onRun }: TextActionProps) {
  const [text, setText] = useState('')
  const [tried, setTried] = useState(false)
  return (
    <div className="action">
      <TextArea label={label} value={text} onChange={setText} errors={tried ? (error?.errorsFor(field) ?? []) : []} />
      <button type="button" className={secondary ? 'secondary' : undefined} disabled={busy}
        onClick={() => { setTried(true); onRun(text) }}>{button}</button>
    </div>
  )
}

function RecommendAction({ busy, error, onRun }: { busy: boolean; error: ApiError | null; onRun: (r: Recommendation | null, text: string) => void }) {
  const [choice, setChoice] = useState<Recommendation | null>(null)
  const [text, setText] = useState('')
  const [tried, setTried] = useState(false)
  const choiceErrors = tried ? (error?.errorsFor('Recommendation') ?? []) : []
  return (
    <div className="action">
      <fieldset className="choice" aria-invalid={choiceErrors.length > 0}>
        <legend>Recommendation</legend>
        {(['Approve', 'Reject'] as const).map((r) => (
          <label key={r}>
            <input type="radio" name="recommendation" checked={choice === r} onChange={() => setChoice(r)} />
            Recommend {r === 'Approve' ? 'approve' : 'reject'}
          </label>
        ))}
        {choiceErrors.map((m) => <p key={m} className="field-errors">{m}</p>)}
      </fieldset>
      <TextArea label="Comment for the approver" value={text} onChange={setText}
        errors={tried ? (error?.errorsFor('Comment') ?? []) : []} />
      <button type="button" disabled={busy} onClick={() => { setTried(true); onRun(choice, text) }}>Recommend</button>
    </div>
  )
}

interface DecisionProps {
  busy: boolean
  error: ApiError | null
  onApprove?: (text: string) => void
  onReject?: (text: string) => void
}

function DecisionAction({ busy, error, onApprove, onReject }: DecisionProps) {
  const [text, setText] = useState('')
  const [tried, setTried] = useState(false)
  return (
    <div className="action">
      <TextArea label="Reason for the decision" value={text} onChange={setText}
        errors={tried ? (error?.errorsFor('Reason') ?? []) : []} />
      <div className="button-row">
        {onApprove && <button type="button" disabled={busy} onClick={() => { setTried(true); onApprove(text) }}>Approve</button>}
        {onReject && <button type="button" className="danger" disabled={busy} onClick={() => { setTried(true); onReject(text) }}>Reject</button>}
      </div>
    </div>
  )
}
