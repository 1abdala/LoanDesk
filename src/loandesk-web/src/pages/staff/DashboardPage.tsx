import { Link } from 'react-router'
import { staffApi } from '../../api/staff'
import { useAuth } from '../../auth/AuthContext'
import { ErrorList } from '../../components/ErrorList'
import { useLoad } from '../../hooks/useLoad'
import { formatDays } from '../../utils/format'
import { STATUS_LABELS } from '../../utils/labels'

/**
 * US-13. Two headline averages as stat tiles; counts per status as bars in workflow order,
 * one hue, each with its name and figure printed so nothing depends on colour.
 * Averages are rounded to one decimal here; "–" when nothing is decided yet.
 */
export function DashboardPage() {
  const { session } = useAuth()
  const { data, error, loading } = useLoad((signal) => staffApi.dashboard(signal), 'dashboard')
  const canOpenQueue = session?.roles.includes('LoanOfficer') ?? false

  if (!data) {
    return (
      <section>
        <h1>Dashboard</h1>
        {error ? <ErrorList error={error} /> : loading && <p className="muted">Loading…</p>}
      </section>
    )
  }

  const largest = Math.max(1, ...data.countsByStatus.map((c) => c.count))

  return (
    <section>
      <h1>Dashboard</h1>

      <div className="kpi-row">
        <div className="stat-tile">
          <span className="stat-label">Average total time</span>
          <span className="stat-value">{formatDays(data.averageTotalDays)}</span>
          <span className="stat-note">First submission to final decision</span>
        </div>
        <div className="stat-tile">
          <span className="stat-label">Average bank processing time</span>
          <span className="stat-value">{formatDays(data.averageBankProcessingDays)}</span>
          <span className="stat-note">Excluding time waiting for the applicant</span>
        </div>
        <div className="stat-tile">
          <span className="stat-label">Decided applications</span>
          <span className="stat-value">{data.decidedCount}</span>
          <span className="stat-note">Approved or rejected</span>
        </div>
      </div>

      <section className="card">
        <h2 id="counts-heading">Applications by status</h2>
        <ul className="bar-list" aria-labelledby="counts-heading">
          {data.countsByStatus.map(({ status, count }) => (
            <li key={status}>
              <span className="bar-name">
                {canOpenQueue
                  ? <Link to={`/review-queue?status=${status}`}>{STATUS_LABELS[status]}</Link>
                  : STATUS_LABELS[status]}
              </span>
              <span className="bar-track" aria-hidden="true">
                <span className="bar-fill" style={{ width: `${(count / largest) * 100}%` }} />
              </span>
              <span className="bar-value">{count}</span>
            </li>
          ))}
        </ul>
        <p className="muted small">Total (excluding drafts): <strong>{data.totalExcludingDrafts}</strong></p>
      </section>
    </section>
  )
}
