import type { LoanDetails } from '../api/types'
import { formatRinggit } from '../utils/format'

/** Read-only company and loan details, for applications that can no longer be edited. */
export function DetailsView({ details }: { details: LoanDetails }) {
  const rows: [string, string][] = [
    ['Company name', details.companyName ?? '–'],
    ['SSM registration number', details.ssmRegistrationNumber ?? '–'],
    ['Date of incorporation', details.dateOfIncorporation ?? '–'],
    ['Industry', details.industry ?? '–'],
    ['Annual revenue', formatRinggit(details.annualRevenue)],
    ['Requested amount', formatRinggit(details.requestedAmount)],
    ['Tenure', details.tenureMonths == null ? '–' : `${details.tenureMonths} months`],
    ['Purpose', details.purpose ?? '–'],
  ]
  return (
    <dl className="details">
      {rows.map(([label, value]) => (
        <div key={label}><dt>{label}</dt><dd>{value}</dd></div>
      ))}
    </dl>
  )
}
