import { Navigate, Route, Routes } from 'react-router'
import { useAuth } from './auth/AuthContext'
import { RequireAuth } from './auth/RequireAuth'
import { homePathFor, PAGE_ROLES } from './auth/roles'
import { Layout } from './components/Layout'
import { AccessDeniedPage } from './pages/AccessDeniedPage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { RegisterPage } from './pages/RegisterPage'
import { ApplicationPage } from './pages/applicant/ApplicationPage'
import { MyApplicationsPage } from './pages/applicant/MyApplicationsPage'
import { NewApplicationPage } from './pages/applicant/NewApplicationPage'
import { UsersPage } from './pages/admin/UsersPage'
import { ApprovalQueuePage } from './pages/staff/ApprovalQueuePage'
import { DashboardPage } from './pages/staff/DashboardPage'
import { ReviewQueuePage } from './pages/staff/ReviewQueuePage'
import { StaffApplicationPage } from './pages/staff/StaffApplicationPage'

function HomeRedirect() {
  const { session } = useAuth()
  return <Navigate to={session ? homePathFor(session.roles) : '/login'} replace />
}

/** All pages and who may open them (PAGE_ROLES, matching the API policies). */
export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<HomeRedirect />} />
        <Route path="login" element={<LoginPage />} />
        <Route path="register" element={<RegisterPage />} />
        <Route path="access-denied" element={<RequireAuth><AccessDeniedPage /></RequireAuth>} />

        <Route path="my/applications" element={<RequireAuth roles={PAGE_ROLES.applicant}><MyApplicationsPage /></RequireAuth>} />
        <Route path="my/applications/new" element={<RequireAuth roles={PAGE_ROLES.applicant}><NewApplicationPage /></RequireAuth>} />
        <Route path="my/applications/:id" element={<RequireAuth roles={PAGE_ROLES.applicant}><ApplicationPage /></RequireAuth>} />

        <Route path="review-queue" element={<RequireAuth roles={PAGE_ROLES.reviewQueue}><ReviewQueuePage /></RequireAuth>} />
        <Route path="approval-queue" element={<RequireAuth roles={PAGE_ROLES.approvalQueue}><ApprovalQueuePage /></RequireAuth>} />
        <Route path="applications/:id" element={<RequireAuth roles={PAGE_ROLES.staff}><StaffApplicationPage /></RequireAuth>} />
        <Route path="dashboard" element={<RequireAuth roles={PAGE_ROLES.staff}><DashboardPage /></RequireAuth>} />

        <Route path="admin/users" element={<RequireAuth roles={PAGE_ROLES.admin}><UsersPage /></RequireAuth>} />

        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
