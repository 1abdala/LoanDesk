import { Link } from 'react-router'

export function AccessDeniedPage() {
  return (
    <section className="card narrow">
      <h1>Access denied</h1>
      <p>Your account does not have permission to open this page.</p>
      <Link to="/">Go to your start page</Link>
    </section>
  )
}
