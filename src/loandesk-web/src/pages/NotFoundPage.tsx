import { Link } from 'react-router'

export function NotFoundPage({ title = 'Page not found' }: { title?: string }) {
  return (
    <section className="card narrow">
      <h1>{title}</h1>
      <p>It may have been moved, or the address may be wrong.</p>
      <Link to="/">Go to your start page</Link>
    </section>
  )
}
