import type { ApplicantTimelineEntry, LoanApplication, QueueItem, StaffApplication, StaffTimelineEntry } from '../api/types'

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


export function staffApplication(overrides: Partial<StaffApplication> = {}): StaffApplication {
  const { documents, ...details } = application()
  return {
    ...details,
    documents,
    status: 'Submitted',
    applicantId: 'aminah-id',
    recommendation: null,
    recommendedByUserId: null,
    availableActions: ['StartReview'],
    submittedAtUtc: '2026-12-07T02:00:00Z',
    lastUpdatedAtUtc: '2026-12-07T02:00:00Z',
    version: 2,
    ...overrides,
  }
}

export function queueItem(overrides: Partial<QueueItem> = {}): QueueItem {
  return {
    id: APP_ID, companyName: 'Kedai Maju Sdn Bhd', requestedAmount: 180000, tenureMonths: 36,
    status: 'Submitted', recommendation: null,
    submittedAtUtc: '2026-12-07T02:00:00Z', lastUpdatedAtUtc: '2026-12-07T02:00:00Z',
    ...overrides,
  }
}

export const pendingTimeline: StaffTimelineEntry[] = [
  { id: 'e3', action: 'Recommend', fromStatus: 'UnderReview', toStatus: 'PendingApproval', userId: 'o1', userEmail: 'officer1@loandesk.demo', userRole: 'LoanOfficer', recommendation: 'Approve', comment: 'Healthy cash flow, 3 years of trading history.', occurredAtUtc: '2026-12-07T07:00:00Z' },
  { id: 'e2', action: 'StartReview', fromStatus: 'Submitted', toStatus: 'UnderReview', userId: 'o1', userEmail: 'officer1@loandesk.demo', userRole: 'LoanOfficer', recommendation: null, comment: null, occurredAtUtc: '2026-12-07T03:15:00Z' },
  { id: 'e1', action: 'Submit', fromStatus: 'Draft', toStatus: 'Submitted', userId: 'a1', userEmail: 'aminah@kedaimaju.demo', userRole: 'Applicant', recommendation: null, comment: null, occurredAtUtc: '2026-12-07T02:00:00Z' },
]
