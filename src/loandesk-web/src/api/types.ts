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
