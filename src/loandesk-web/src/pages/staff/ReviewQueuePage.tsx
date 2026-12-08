import { useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import { staffApi, type QueueFilter } from '../../api/staff'
import type { ApplicationStatus } from '../../api/types'
import { ErrorList } from '../../components/ErrorList'
import { useLoad } from '../../hooks/useLoad'
import { STATUS_LABELS } from '../../utils/labels'
import { QueueTable } from './QueueTable'

const FILTER_KEYS = ['status', 'minAmount', 'maxAmount', 'submittedFrom', 'submittedTo'] as const
type FilterKey = (typeof FILTER_KEYS)[number]
const STAFF_STATUSES = (Object.keys(STATUS_LABELS) as ApplicationStatus[]).filter((s) => s !== 'Draft')

/**
 * US-07: every application after Draft, oldest submission first. The filters live in the
 * address (?status=Submitted&page=2), so back, reload and shared links show the same list.
 */
export function ReviewQueuePage() {
  const [params, setParams] = useSearchParams()
  const filter: QueueFilter = Object.fromEntries([...params.entries()])
  const queue = useLoad((signal) => staffApi.reviewQueue(filter, signal), params.toString())

  const [form, setForm] = useState<Record<FilterKey, string>>(() =>
    Object.fromEntries(FILTER_KEYS.map((k) => [k, params.get(k) ?? ''])) as Record<FilterKey, string>)

  const apply = (event: FormEvent) => {
    event.preventDefault()
    // A new filter starts again at page 1.
    setParams(Object.fromEntries(Object.entries(form).filter(([, v]) => v !== '')))
  }
  const clear = () => {
    setForm(Object.fromEntries(FILTER_KEYS.map((k) => [k, ''])) as Record<FilterKey, string>)
    setParams({})
  }
  const goToPage = (page: number) => {
    const next = new URLSearchParams(params)
    next.set('page', String(page))
    setParams(next)
  }
  const set = (key: FilterKey) => (e: { target: { value: string } }) => setForm((f) => ({ ...f, [key]: e.target.value }))

  return (
    <section>
      <h1>Review queue</h1>
      <form className="filters card" onSubmit={apply} aria-label="Filters">
        <div className="field">
          <label htmlFor="f-status">Status</label>
          <select id="f-status" value={form.status} onChange={set('status')}>
            <option value="">All (except Draft)</option>
            {STAFF_STATUSES.map((s) => <option key={s} value={s}>{STATUS_LABELS[s]}</option>)}
          </select>
        </div>
        <div className="field">
          <label htmlFor="f-min">Amount from (RM)</label>
          <input id="f-min" type="number" min="0" value={form.minAmount} onChange={set('minAmount')} />
        </div>
        <div className="field">
          <label htmlFor="f-max">Amount to (RM)</label>
          <input id="f-max" type="number" min="0" value={form.maxAmount} onChange={set('maxAmount')} />
        </div>
        <div className="field">
          <label htmlFor="f-from">Submitted from</label>
          <input id="f-from" type="date" value={form.submittedFrom} onChange={set('submittedFrom')} />
        </div>
        <div className="field">
          <label htmlFor="f-to">Submitted to</label>
          <input id="f-to" type="date" value={form.submittedTo} onChange={set('submittedTo')} />
        </div>
        <div className="filter-actions">
          <button type="submit">Apply</button>
          <button type="button" className="secondary" onClick={clear}>Clear</button>
        </div>
      </form>
      <ErrorList error={queue.error} />
      {queue.loading && !queue.data && <p className="muted">Loading…</p>}
      {queue.data && <QueueTable result={queue.data} onPage={goToPage} emptyText="No applications match these filters." />}
    </section>
  )
}
