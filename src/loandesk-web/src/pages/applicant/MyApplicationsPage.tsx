import { Link } from 'react-router'
import { applicantApi } from '../../api/applicant'
import { ErrorList } from '../../components/ErrorList'
import { StatusBadge } from '../../components/StatusBadge'
import { useLoad } from '../../hooks/useLoad'
import { formatDateTimeMyt, formatRinggit } from '../../utils/format'

/** US-05 #1: the applicant's own applications, most recently changed first. */
export function MyApplicationsPage() {
  const { data, error, loading } = useLoad((signal) => applicantApi.list(signal), 'my-applications')

  return (
    <section>
      <div className="page-title">
        <h1>My applications</h1>
        <Link className="button" to="/my/applications/new">New application</Link>
      </div>
      <ErrorList error={error} />
      {loading && !data && <p className="muted">Loading…</p>}
      {data && data.length === 0 && (
        <p className="card">You have no applications yet. Click <strong>New application</strong> to start one.</p>
      )}
      {data && data.length > 0 && (
        <table>
          <thead>
            <tr><th>Company</th><th className="number">Amount</th><th>Status</th><th>Last updated</th></tr>
          </thead>
          <tbody>
            {data.map((a) => (
              <tr key={a.id}>
                <td><Link to={`/my/applications/${a.id}`}>{a.companyName ?? '(no company name yet)'}</Link></td>
                <td className="number">{formatRinggit(a.requestedAmount)}</td>
                <td><StatusBadge status={a.status} /></td>
                <td>{formatDateTimeMyt(a.lastUpdatedAtUtc)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}
