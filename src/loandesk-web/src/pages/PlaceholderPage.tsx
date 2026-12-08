/** Temporary page for routes whose screens are built in the next steps. */
export function PlaceholderPage({ title }: { title: string }) {
  return (
    <section>
      <h1>{title}</h1>
      <p className="muted">This screen is not built yet.</p>
    </section>
  )
}
