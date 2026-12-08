import type { Role } from '../api/types'

export const ROLE_LABELS: Record<Role, string> = {
  Applicant: 'Applicant',
  LoanOfficer: 'Loan Officer',
  Approver: 'Approver',
  Admin: 'Admin',
}

export function hasAnyRole(userRoles: readonly Role[], allowed: readonly Role[]): boolean {
  return allowed.some((role) => userRoles.includes(role))
}

/**
 * Which roles may open which page: the single source for both the routes (App.tsx) and
 * the menu below. The API enforces the same rules with its policies; the UI only avoids
 * showing pages and links that would end in 403.
 */
export const PAGE_ROLES = {
  applicant: ['Applicant'],
  reviewQueue: ['LoanOfficer'],
  approvalQueue: ['Approver'],
  staff: ['LoanOfficer', 'Approver'], // application details and dashboard (Staff policy)
  admin: ['Admin'],
} as const satisfies Record<string, readonly Role[]>

export interface NavItem {
  to: string
  label: string
  roles: readonly Role[]
}

/** The main menu, in display order. */
export const NAV_ITEMS: readonly NavItem[] = [
  { to: '/my/applications', label: 'My applications', roles: PAGE_ROLES.applicant },
  { to: '/review-queue', label: 'Review queue', roles: PAGE_ROLES.reviewQueue },
  { to: '/approval-queue', label: 'Approval queue', roles: PAGE_ROLES.approvalQueue },
  { to: '/dashboard', label: 'Dashboard', roles: PAGE_ROLES.staff },
  { to: '/admin/users', label: 'Users', roles: PAGE_ROLES.admin },
]

export function navItemsFor(userRoles: readonly Role[]): NavItem[] {
  return NAV_ITEMS.filter((item) => hasAnyRole(userRoles, item.roles))
}

/** The first page after login: the first menu entry this user may open. */
export function homePathFor(userRoles: readonly Role[]): string {
  return navItemsFor(userRoles)[0]?.to ?? '/access-denied'
}
