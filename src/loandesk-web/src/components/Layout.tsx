import { NavLink, Outlet, useNavigate } from 'react-router'
import { useAuth } from '../auth/AuthContext'
import { navItemsFor, ROLE_LABELS } from '../auth/roles'

/** Page frame for logged-in users: header, role-based menu and the current page. */
export function Layout() {
  const { session, logout } = useAuth()
  const navigate = useNavigate()
  if (!session) return <Outlet />

  const handleLogout = () => {
    logout()
    navigate('/login')
  }

  return (
    <div className="app">
      <header className="app-header">
        <span className="brand">LoanDesk</span>
        <nav aria-label="Main menu">
          {navItemsFor(session.roles).map((item) => (
            <NavLink key={item.to} to={item.to}>{item.label}</NavLink>
          ))}
        </nav>
        <div className="user">
          <span>
            {session.email}
            <small>{session.roles.map((r) => ROLE_LABELS[r]).join(', ')}</small>
          </span>
          <button type="button" className="secondary" onClick={handleLogout}>Log out</button>
        </div>
      </header>
      <main className="app-main">
        <Outlet />
      </main>
    </div>
  )
}
