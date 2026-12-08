// The applicant endpoints (api/my/applications), one function per call.
import { apiDownload, apiRequest } from './client'
import type { ApplicantTimelineEntry, DocumentInfo, LoanApplication, LoanApplicationSummary, LoanDetails } from './types'

const base = '/api/my/applications'

export const applicantApi = {
  list: (signal?: AbortSignal) => apiRequest<LoanApplicationSummary[]>(base, { signal }),
  get: (id: string, signal?: AbortSignal) => apiRequest<LoanApplication>(`${base}/${id}`, { signal }),
  timeline: (id: string, signal?: AbortSignal) => apiRequest<ApplicantTimelineEntry[]>(`${base}/${id}/timeline`, { signal }),

  createDraft: (details: LoanDetails) => apiRequest<LoanApplication>(base, { method: 'POST', body: details }),
  saveDraft: (id: string, details: LoanDetails) => apiRequest<LoanApplication>(`${base}/${id}`, { method: 'PUT', body: details }),
  /** Submit a draft, or resubmit after an information request (the API decides which). */
  submit: (id: string, comment?: string) =>
    apiRequest<LoanApplication>(`${base}/${id}/submit`, { method: 'POST', body: { comment: comment || null } }),

  uploadDocument: (id: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return apiRequest<DocumentInfo>(`${base}/${id}/documents`, { method: 'POST', body: form })
  },
  deleteDocument: (id: string, documentId: string) =>
    apiRequest<void>(`${base}/${id}/documents/${documentId}`, { method: 'DELETE' }),
  downloadDocument: (id: string, documentId: string) => apiDownload(`${base}/${id}/documents/${documentId}`),
}
