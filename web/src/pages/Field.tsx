import { cloneElement, isValidElement, type ReactNode } from 'react'
import type { FieldErrors } from '../api/types'

interface FieldProps {
  id: string
  label: string
  hint?: string
  errors: FieldErrors
  /** The API error key for this input, when it differs from the id (defaults to the id). */
  errorKey?: string
  children: ReactNode
}

/**
 * A label, an input and the API's errors for that input. The input is passed as a child; Field links
 * it to the label and the error text through the id, so screen readers announce the error too.
 */
export function Field({ id, label, hint, errors, errorKey = id, children }: FieldProps) {
  const messages = errors[errorKey] ?? []
  const errorId = `${id}-error`
  return (
    <div className={`field ${messages.length > 0 ? 'has-error' : ''}`}>
      <label htmlFor={id}>{label}</label>
      <FieldInput id={id} invalid={messages.length > 0} errorId={errorId}>
        {children}
      </FieldInput>
      {hint && <div className="muted small">{hint}</div>}
      {messages.length > 0 && (
        <div id={errorId} className="error-text">
          {messages.join(' ')}
        </div>
      )}
    </div>
  )
}

function FieldInput({
  id,
  invalid,
  errorId,
  children,
}: {
  id: string
  invalid: boolean
  errorId: string
  children: ReactNode
}) {
  if (!isValidElement<Record<string, unknown>>(children)) {
    return children
  }
  return cloneElement(children, {
    id,
    name: id,
    'aria-invalid': invalid || undefined,
    'aria-describedby': invalid ? errorId : undefined,
  })
}
