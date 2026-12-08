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

/** The audit trail as staff read it (US-12). Recommendations name their direction. */
export function staffActionLabel(action: LoanAction, recommendation: 'Approve' | 'Reject' | null): string {
  switch (action) {
    case 'Create': return 'Application created'
    case 'Submit': return 'Submitted by applicant'
    case 'Resubmit': return 'Resubmitted by applicant'
    case 'StartReview': return 'Review started'
    case 'RequestInfo': return 'Information requested'
    case 'Recommend': return recommendation === 'Reject' ? 'Recommended: reject' : 'Recommended: approve'
    case 'ReturnForReview': return 'Returned for review'
    case 'Approve': return 'Approved'
    case 'Reject': return 'Rejected'
  }
}
