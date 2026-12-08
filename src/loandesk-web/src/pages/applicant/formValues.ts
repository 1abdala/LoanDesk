import type { LoanDetails } from '../../api/types'

/** What the inputs hold: always text, so an empty field is "" rather than null or NaN. */
export type DetailsFormValues = Record<keyof LoanDetails, string>

export const DETAIL_FIELDS: (keyof LoanDetails)[] = [
  'companyName', 'ssmRegistrationNumber', 'dateOfIncorporation', 'industry',
  'annualRevenue', 'requestedAmount', 'purpose', 'tenureMonths',
]

export function toFormValues(details: LoanDetails | null): DetailsFormValues {
  const text = (value: string | number | null | undefined) => (value == null ? '' : String(value))
  return {
    companyName: text(details?.companyName),
    ssmRegistrationNumber: text(details?.ssmRegistrationNumber),
    dateOfIncorporation: text(details?.dateOfIncorporation),
    industry: text(details?.industry),
    annualRevenue: text(details?.annualRevenue),
    requestedAmount: text(details?.requestedAmount),
    purpose: text(details?.purpose),
    tenureMonths: text(details?.tenureMonths),
  }
}

/**
 * Empty fields become null (a draft may be incomplete, US-02 #3). Numbers are sent as
 * typed; the API checks their format and the eligibility rules, so the rules live in one place.
 */
export function toDetails(values: DetailsFormValues): LoanDetails {
  const text = (value: string) => (value.trim() === '' ? null : value.trim())
  const number = (value: string) => (value.trim() === '' ? null : Number(value))
  return {
    companyName: text(values.companyName),
    ssmRegistrationNumber: text(values.ssmRegistrationNumber),
    dateOfIncorporation: text(values.dateOfIncorporation),
    industry: text(values.industry),
    annualRevenue: number(values.annualRevenue),
    requestedAmount: number(values.requestedAmount),
    purpose: text(values.purpose),
    tenureMonths: number(values.tenureMonths),
  }
}
