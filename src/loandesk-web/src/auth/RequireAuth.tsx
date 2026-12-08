import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import type { Role } from '../api/types'
import { AccessDeniedPage } from '../pages/AccessDeniedPage'
import { useAuth } from './AuthContext'
import { hasAnyRole } from './roles'

interface Props {
  /** Roles allowed to open the page. Omit for "any logged-in user". */
  roles?: readonly Role[]
  children: ReactNode
}

/**
 * Not logged in: go to the login page and come back afterwards.
 * Logged in with the wrong role: "Access denied" at the same address (UAT-38, UAT-39).
 * This only decides what the UI shows; the API checks every request itself.
 */
export function RequireAuth({ roles, children }: Props) {
  const { session } = useAuth()
  const location = useLocation()

  if (!session) {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  }
  if (roles && !hasAnyRole(session.roles, roles)) {
    return <AccessDeniedPage />
  }
  return children
}
