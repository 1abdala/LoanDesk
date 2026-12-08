import { useLocation, useSearchParams } from 'react-router'
import { staffApi } from '../../api/staff'
import { ErrorList } from '../../components/ErrorList'
import { useLoad } from '../../hooks/useLoad'
import { QueueTable } from './QueueTable'

/** US-10 #1: applications waiting for a final decision, each with the officer's recommendation. */
export function ApprovalQueuePage() {
  const [params, setParams] = useSearchParams()
  const notice = (useLocation().state as { notice?: string } | null)?.notice
  const page = params.get('page') ?? undefined
  const queue = useLoad((signal) => staffApi.approvalQueue(page, signal), params.toString())

  return (
    <section>
      <h1>Approval queue</h1>
      {notice && <p className="notice success" role="status">{notice}</p>}
      <ErrorList error={queue.error} />
      {queue.loading && !queue.data && <p className="muted">Loading…</p>}
      {queue.data && (
        <QueueTable result={queue.data} onPage={(p) => setParams({ page: String(p) })}
          emptyText="No applications are waiting for a decision." />
      )}
    </section>
  )
}
