import type { ApiError } from '../api/client'

/** All messages of a failed request, e.g. every reason a submission was refused (US-04 #6). */
export function ErrorList({ error, title }: { error: ApiError | null; title?: string }) {
  if (!error) return null
  const messages = error.allMessages()
  return (
    <div className="notice error" role="alert">
      {title && <strong>{title}</strong>}
      {messages.length === 1 && !title ? messages[0] : (
        <ul>{messages.map((m) => <li key={m}>{m}</li>)}</ul>
      )}
    </div>
  )
}
