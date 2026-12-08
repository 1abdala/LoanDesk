import type { ApplicantTimelineEntry, LoanApplication } from '../api/types'

export const APP_ID = '0193a2b4-0000-7000-8000-000000000001'

/** Fictional application as the API returns it (UAT App A). */
export function application(overrides: Partial<LoanApplication> = {}): LoanApplication {
  return {
    id: APP_ID,
    status: 'Draft',
    companyName: 'Kedai Maju Sdn Bhd',
    ssmRegistrationNumber: '202001012345',
    dateOfIncorporation: '2023-12-01',
    industry: 'Retail',
    annualRevenue: 850000,
    requestedAmount: 180000,
    purpose: 'Purchase of delivery van',
    tenureMonths: 36,
    documents: [{ id: 'doc-1', fileName: 'financial-statement.pdf', sizeBytes: 1048576, uploadedAtUtc: '2026-12-07T02:00:00Z' }],
    canEdit: true,
    canSubmit: true,
    createdAtUtc: '2026-12-07T01:00:00Z',
    lastUpdatedAtUtc: '2026-12-07T02:00:00Z',
    messageFromBank: null,
    ...overrides,
  }
}

export const createdOnly: ApplicantTimelineEntry[] = [
  { action: 'Create', fromStatus: null, toStatus: 'Draft', actor: 'You', message: null, occurredAtUtc: '2026-12-07T01:00:00Z' },
]
