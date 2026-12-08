import type { StaffTimelineEntry } from '../../api/types'
import { ROLE_LABELS } from '../../auth/roles'
import { StatusBadge } from '../../components/StatusBadge'
import { formatDateTimeMyt } from '../../utils/format'
import { staffActionLabel } from '../../utils/labels'

/** US-12: the full audit trail, newest first: who, role, when (MYT), from and to status, comment. */
export function StaffTimeline({ entries }: { entries: StaffTimelineEntry[] }) {
  return (
    <section className="card">
      <h2 id="audit-heading">Audit trail</h2>
      <ol className="timeline" aria-labelledby="audit-heading">
        {entries.map((e) => (
          <li key={e.id}>
            <div className="timeline-head">
              <strong>{staffActionLabel(e.action, e.recommendation)}</strong>
              {e.fromStatus && <><StatusBadge status={e.fromStatus} /><span aria-label="to">→</span></>}
              <StatusBadge status={e.toStatus} />
            </div>
            <div className="muted">
              {formatDateTimeMyt(e.occurredAtUtc)} · {e.userEmail ?? 'Unknown user'} ({ROLE_LABELS[e.userRole]})
            </div>
            {e.comment && <p className="timeline-message">{e.comment}</p>}
          </li>
        ))}
      </ol>
    </section>
  )
}
