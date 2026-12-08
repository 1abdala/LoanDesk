import type { ApplicationStatus } from '../api/types'
import { STATUS_LABELS } from '../utils/labels'

export function StatusBadge({ status }: { status: ApplicationStatus }) {
  return <span className={`badge badge-${status}`}>{STATUS_LABELS[status]}</span>
}
