import type { ApplicantTimelineEntry } from '../../api/types'
import { StatusBadge } from '../../components/StatusBadge'
import { formatDateTimeMyt } from '../../utils/format'
import { APPLICANT_ACTION_LABELS } from '../../utils/labels'

/** US-05 #2 / A-16: newest first; the API has already removed everything internal. */
export function ApplicantTimeline({ entries }: { entries: ApplicantTimelineEntry[] }) {
  return (
    <section className="card">
      <h2 id="history-heading">History</h2>
      <ol className="timeline" aria-labelledby="history-heading">
        {entries.map((e, index) => (
          <li key={`${e.occurredAtUtc}-${index}`}>
            <div className="timeline-head">
              <strong>{APPLICANT_ACTION_LABELS[e.action]}</strong>
              <StatusBadge status={e.toStatus} />
            </div>
            <div className="muted">{formatDateTimeMyt(e.occurredAtUtc)} · {e.actor}</div>
            {e.message && <p className="timeline-message">{e.message}</p>}
          </li>
        ))}
      </ol>
    </section>
  )
}
