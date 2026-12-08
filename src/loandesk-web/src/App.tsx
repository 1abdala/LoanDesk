import { Navigate, Route, Routes } from 'react-router'
import { useAuth } from './auth/AuthContext'
import { RequireAuth } from './auth/RequireAuth'
import { homePathFor, PAGE_ROLES } from './auth/roles'
import { Layout } from './components/Layout'
import { AccessDeniedPage } from './pages/AccessDeniedPage'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { PlaceholderPage } from './pages/PlaceholderPage'
import { RegisterPage } from './pages/RegisterPage'
import { ApplicationPage } from './pages/applicant/ApplicationPage'
import { MyApplicationsPage } from './pages/applicant/MyApplicationsPage'
import { NewApplicationPage } from './pages/applicant/NewApplicationPage'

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

        <Route path="review-queue" element={<RequireAuth roles={PAGE_ROLES.reviewQueue}><PlaceholderPage title="Review queue" /></RequireAuth>} />
        <Route path="approval-queue" element={<RequireAuth roles={PAGE_ROLES.approvalQueue}><PlaceholderPage title="Approval queue" /></RequireAuth>} />
        <Route path="applications/:id" element={<RequireAuth roles={PAGE_ROLES.staff}><PlaceholderPage title="Application" /></RequireAuth>} />
        <Route path="dashboard" element={<RequireAuth roles={PAGE_ROLES.staff}><PlaceholderPage title="Dashboard" /></RequireAuth>} />

        <Route path="admin/users" element={<RequireAuth roles={PAGE_ROLES.admin}><PlaceholderPage title="Users" /></RequireAuth>} />

        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
