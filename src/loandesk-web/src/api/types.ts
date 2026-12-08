// TypeScript shapes of the API contracts (LoanDesk.Api / LoanDesk.Application).
// Enums are sent as strings by the API (JsonStringEnumConverter).

export type Role = 'Applicant' | 'LoanOfficer' | 'Approver' | 'Admin'

export interface LoginResponse {
  accessToken: string
  expiresAtUtc: string
  userId: string
  email: string
  roles: Role[]
}

export interface CurrentUser {
  userId: string
  email: string
  roles: Role[]
}

export type ApplicationStatus =
  | 'Draft' | 'Submitted' | 'UnderReview' | 'InfoRequested' | 'PendingApproval' | 'Approved' | 'Rejected'

export type LoanAction =
  | 'Create' | 'Submit' | 'StartReview' | 'RequestInfo' | 'Resubmit'
  | 'Recommend' | 'Approve' | 'Reject' | 'ReturnForReview'

/** The fields an applicant fills in. All optional while the application is a draft. */
export interface LoanDetails {
  companyName: string | null
  ssmRegistrationNumber: string | null
  dateOfIncorporation: string | null // "YYYY-MM-DD"
  industry: string | null
  annualRevenue: number | null
  requestedAmount: number | null
  purpose: string | null
  tenureMonths: number | null
}

export interface DocumentInfo {
  id: string
  fileName: string
  sizeBytes: number
  uploadedAtUtc: string
}

export interface LoanApplicationSummary {
  id: string
  companyName: string | null
  requestedAmount: number | null
  status: ApplicationStatus
  lastUpdatedAtUtc: string
}

export interface LoanApplication extends LoanDetails {
  id: string
  status: ApplicationStatus
  documents: DocumentInfo[]
  canEdit: boolean
  canSubmit: boolean
  createdAtUtc: string
  lastUpdatedAtUtc: string
  /** The officer's question (Info Requested) or the standard rejection message (A-16). */
  messageFromBank: string | null
}

export interface ApplicantTimelineEntry {
  action: LoanAction
  fromStatus: ApplicationStatus | null
  toStatus: ApplicationStatus
  actor: 'You' | 'Bank'
  message: string | null
  occurredAtUtc: string
}

export type Recommendation = 'Approve' | 'Reject'

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface QueueItem {
  id: string
  companyName: string | null
  requestedAmount: number | null
  tenureMonths: number | null
  status: ApplicationStatus
  recommendation: Recommendation | null
  submittedAtUtc: string | null
  lastUpdatedAtUtc: string
}

export interface StaffApplication extends LoanDetails {
  id: string
  status: ApplicationStatus
  applicantId: string
  documents: DocumentInfo[]
  recommendation: Recommendation | null
  recommendedByUserId: string | null
  /** What this user may do now: allowed by the state machine, the user's roles and four-eyes. */
  availableActions: LoanAction[]
  submittedAtUtc: string | null
  lastUpdatedAtUtc: string
  version: number
}

export interface StaffTimelineEntry {
  id: string
  action: LoanAction
  fromStatus: ApplicationStatus | null
  toStatus: ApplicationStatus
  userId: string
  userEmail: string | null
  userRole: Role
  recommendation: Recommendation | null
  comment: string | null
  occurredAtUtc: string
}

export interface Dashboard {
  countsByStatus: { status: ApplicationStatus; count: number }[]
  totalExcludingDrafts: number
  decidedCount: number
  averageTotalDays: number | null
  averageBankProcessingDays: number | null
}

export interface UserSummary {
  userId: string
  email: string
  roles: Role[]
}
