import { Link } from 'react-router'
import type { PagedResult, QueueItem } from '../../api/types'
import { StatusBadge } from '../../components/StatusBadge'
import { formatDateMyt, formatDateTimeMyt, formatRinggit } from '../../utils/format'

interface Props {
  result: PagedResult<QueueItem>
  onPage: (page: number) => void
  emptyText: string
}

/** Queue rows, oldest submission first (the API's order), with paging (NFR-21: 20 per page). */
export function QueueTable({ result, onPage, emptyText }: Props) {
  if (result.items.length === 0) return <p className="card muted">{emptyText}</p>

  return (
    <>
      <table>
        <thead>
          <tr>
            <th>Company</th><th className="number">Amount</th><th className="number">Tenure</th>
            <th>Status</th><th>Recommendation</th><th>Submitted</th><th>Last updated</th>
          </tr>
        </thead>
        <tbody>
          {result.items.map((item) => (
            <tr key={item.id}>
              <td><Link to={`/applications/${item.id}`}>{item.companyName ?? '(no name)'}</Link></td>
              <td className="number">{formatRinggit(item.requestedAmount)}</td>
              <td className="number">{item.tenureMonths == null ? '–' : `${item.tenureMonths} mo`}</td>
              <td><StatusBadge status={item.status} /></td>
              <td>{item.recommendation ?? '–'}</td>
              <td>{item.submittedAtUtc ? formatDateMyt(item.submittedAtUtc) : '–'}</td>
              <td>{formatDateTimeMyt(item.lastUpdatedAtUtc)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <nav className="pager" aria-label="Pages">
        <button type="button" className="secondary" disabled={result.page <= 1} onClick={() => onPage(result.page - 1)}>
          Previous
        </button>
        <span>Page {result.page} of {result.totalPages} ({result.totalCount} applications)</span>
        <button type="button" className="secondary" disabled={result.page >= result.totalPages} onClick={() => onPage(result.page + 1)}>
          Next
        </button>
      </nav>
    </>
  )
}
