import type { ApplicationStatus, LoanAction } from '../api/types'

export const STATUS_LABELS: Record<ApplicationStatus, string> = {
  Draft: 'Draft',
  Submitted: 'Submitted',
  UnderReview: 'Under Review',
  InfoRequested: 'Info Requested',
  PendingApproval: 'Pending Approval',
  Approved: 'Approved',
  Rejected: 'Rejected',
}

/** What happened, in words for the applicant's timeline. Internal detail is not described (A-16). */
export const APPLICANT_ACTION_LABELS: Record<LoanAction, string> = {
  Create: 'Application created',
  Submit: 'Application submitted',
  StartReview: 'Review started',
  RequestInfo: 'More information requested',
  Resubmit: 'Application resubmitted',
  Recommend: 'Sent for final approval',
  ReturnForReview: 'Returned for further review',
  Approve: 'Application approved',
  Reject: 'Application not approved',
}
