import { useId, type InputHTMLAttributes } from 'react'

interface Props extends InputHTMLAttributes<HTMLInputElement> {
  label: string
  errors?: string[]
  hint?: string
}

/** A labelled input with its validation messages, linked for screen readers. */
export function FormField({ label, errors = [], hint, ...input }: Props) {
  const id = useId()
  const describedBy = [hint && `${id}-hint`, errors.length > 0 && `${id}-errors`].filter(Boolean).join(' ')

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input id={id} aria-invalid={errors.length > 0} aria-describedby={describedBy || undefined} {...input} />
      {hint && <p id={`${id}-hint`} className="hint">{hint}</p>}
      {errors.length > 0 && (
        <ul id={`${id}-errors`} className="field-errors">
          {errors.map((message) => <li key={message}>{message}</li>)}
        </ul>
      )}
    </div>
  )
}
