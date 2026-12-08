import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { staffApi } from '../../api/staff'
import type { ApplicationStatus, StaffApplication } from '../../api/types'
import { useAuth } from '../../auth/AuthContext'
import { DetailsView } from '../../components/DetailsView'
import { ErrorList } from '../../components/ErrorList'
import { StatusBadge } from '../../components/StatusBadge'
import { useLoad } from '../../hooks/useLoad'
import { saveBlob } from '../../utils/download'
import { formatDateTimeMyt, formatFileSize } from '../../utils/format'
import { NotFoundPage } from '../NotFoundPage'
import { ActionsPanel } from './ActionsPanel'
import { StaffTimeline } from './StaffTimeline'

const APPROVER_VISIBLE: ApplicationStatus[] = ['PendingApproval', 'Approved', 'Rejected']

/** US-07 - US-12: an application as staff see it. Read-only details; actions depend on role and status. */
export function StaffApplicationPage() {
  const { id = '' } = useParams()
  const { session } = useAuth()
  const loaded = useLoad((signal) => staffApi.get(id, signal), id)
  const timeline = useLoad((signal) => staffApi.timeline(id, signal), id)

  // After an action the API returns the updated application; it is shown directly,
  // because after a return for review an approver may no longer load it (FR-30).
  const [updated, setUpdated] = useState<StaffApplication | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [downloadError, setDownloadError] = useState<ApiError | null>(null)

  if (loaded.error?.status === 404) return <NotFoundPage title="Application not found" />
  if (loaded.error) return <ErrorList error={loaded.error} />
  const application = updated ?? loaded.data
  if (!application) return <p className="muted">Loading…</p>

  // Mirrors the API's visibility rule (StaffApplicationService.CanView) only to avoid
  // requests that would now return 404; the API still decides. An approver-only user
  // reaches an Approved or Rejected application here only by having decided it.
  const isOfficer = session?.roles.includes('LoanOfficer') ?? false
  const visibleTo = (status: ApplicationStatus) => isOfficer || APPROVER_VISIBLE.includes(status)
  const stillVisible = visibleTo(application.status)

  const handleDone = (result: StaffApplication, text: string) => {
    setUpdated(result)
    setMessage(text)
    if (visibleTo(result.status)) timeline.reload()
  }

  const download = async (documentId: string) => {
    try {
      const { blob, fileName } = await staffApi.downloadDocument(application.id, documentId)
      saveBlob(blob, fileName)
    } catch (e) {
      setDownloadError(e instanceof ApiError ? e : new ApiError(0, 'Could not download the file.'))
    }
  }

  const latestRecommendation = timeline.data?.find((e) => e.action === 'Recommend')

  return (
    <section className="application">
      <p><Link to={isOfficer ? '/review-queue' : '/approval-queue'}>← Back to the queue</Link></p>
      <div className="page-title">
        <h1>{application.companyName ?? '(no company name)'}</h1>
        <StatusBadge status={application.status} />
      </div>
      <p className="muted small">
        Application number: <code>{application.id}</code>
        {application.submittedAtUtc && <> · First submitted {formatDateTimeMyt(application.submittedAtUtc)}</>}
      </p>

      {message && (
        <div className="notice success" role="status">
          {message}
          {!stillVisible && <> It has left your approval queue. <Link to="/approval-queue">Back to the approval queue</Link></>}
        </div>
      )}

      {application.recommendation && (
        <div className="notice info">
          <strong>Officer's recommendation: {application.recommendation}</strong>
          {latestRecommendation?.comment && <p>{latestRecommendation.comment}</p>}
          {latestRecommendation?.userEmail && <p className="muted small">by {latestRecommendation.userEmail}</p>}
        </div>
      )}

      <ActionsPanel key={`${application.status}:${application.version}`} application={application} onDone={handleDone} />

      <section className="card">
        <h2>Company and loan details</h2>
        <DetailsView details={application} />
      </section>

      {stillVisible && (
        <section className="card">
          <h2>Supporting documents</h2>
          <ErrorList error={downloadError} />
          {application.documents.length === 0 ? <p className="muted">No documents.</p> : (
            <table>
              <thead><tr><th>File</th><th className="number">Size</th><th>Uploaded</th><th /></tr></thead>
              <tbody>
                {application.documents.map((d) => (
                  <tr key={d.id}>
                    <td>{d.fileName}</td>
                    <td className="number">{formatFileSize(d.sizeBytes)}</td>
                    <td>{formatDateTimeMyt(d.uploadedAtUtc)}</td>
                    <td className="row-actions">
                      <button type="button" className="link" aria-label={`Download ${d.fileName}`} onClick={() => download(d.id)}>
                        Download
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>
      )}

      {stillVisible && timeline.data && <StaffTimeline entries={timeline.data} />}
    </section>
  )
}
