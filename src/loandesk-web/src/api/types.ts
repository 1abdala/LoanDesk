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
