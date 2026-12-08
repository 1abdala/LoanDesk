// Staff endpoints (api/applications, api/dashboard) and admin endpoints (api/admin/users).
import { apiDownload, apiRequest } from './client'
import type {
  Dashboard, PagedResult, QueueItem, Recommendation, Role, StaffApplication, StaffTimelineEntry, UserSummary,
} from './types'

const base = '/api/applications'

export interface QueueFilter {
  status?: string
  minAmount?: string
  maxAmount?: string
  submittedFrom?: string
  submittedTo?: string
  page?: string
}

/** Only the filters that are set become query parameters. */
export function toQueryString(filter: Record<string, string | undefined>): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(filter)) {
    if (value) params.set(key, value)
  }
  const query = params.toString()
  return query ? `?${query}` : ''
}

export const staffApi = {
  reviewQueue: (filter: QueueFilter, signal?: AbortSignal) =>
    apiRequest<PagedResult<QueueItem>>(`${base}/review-queue${toQueryString({ ...filter })}`, { signal }),
  approvalQueue: (page: string | undefined, signal?: AbortSignal) =>
    apiRequest<PagedResult<QueueItem>>(`${base}/approval-queue${toQueryString({ page })}`, { signal }),

  get: (id: string, signal?: AbortSignal) => apiRequest<StaffApplication>(`${base}/${id}`, { signal }),
  timeline: (id: string, signal?: AbortSignal) => apiRequest<StaffTimelineEntry[]>(`${base}/${id}/timeline`, { signal }),
  downloadDocument: (id: string, documentId: string) => apiDownload(`${base}/${id}/documents/${documentId}`),

  startReview: (id: string) => apiRequest<StaffApplication>(`${base}/${id}/start-review`, { method: 'POST' }),
  requestInfo: (id: string, comment: string) =>
    apiRequest<StaffApplication>(`${base}/${id}/request-info`, { method: 'POST', body: { comment } }),
  recommend: (id: string, recommendation: Recommendation | null, comment: string) =>
    apiRequest<StaffApplication>(`${base}/${id}/recommend`, { method: 'POST', body: { recommendation, comment } }),
  approve: (id: string, reason: string) =>
    apiRequest<StaffApplication>(`${base}/${id}/approve`, { method: 'POST', body: { reason } }),
  reject: (id: string, reason: string) =>
    apiRequest<StaffApplication>(`${base}/${id}/reject`, { method: 'POST', body: { reason } }),
  returnForReview: (id: string, comment: string) =>
    apiRequest<StaffApplication>(`${base}/${id}/return-for-review`, { method: 'POST', body: { comment } }),

  dashboard: (signal?: AbortSignal) => apiRequest<Dashboard>('/api/dashboard', { signal }),
}

export const adminApi = {
  users: (signal?: AbortSignal) => apiRequest<UserSummary[]>('/api/admin/users', { signal }),
  createUser: (email: string, temporaryPassword: string, roles: Role[]) =>
    apiRequest<UserSummary>('/api/admin/users', { method: 'POST', body: { email, temporaryPassword, roles } }),
  updateRoles: (userId: string, roles: Role[]) =>
    apiRequest<UserSummary>(`/api/admin/users/${encodeURIComponent(userId)}/roles`, { method: 'PUT', body: { roles } }),
}
