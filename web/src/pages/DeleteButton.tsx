import { useState } from 'react'

interface DeleteButtonProps {
  /** What is being deleted, for the accessible names: "Delete Due in 3 days". */
  name: string
  onDelete: () => Promise<void>
}

/**
 * A two-step delete: the first click asks "Delete?", the second does it. Inline instead of
 * window.confirm, so it matches the page and tests can click through it.
 */
export function DeleteButton({ name, onDelete }: DeleteButtonProps) {
  const [step, setStep] = useState<'idle' | 'confirm' | 'deleting'>('idle')
  const [error, setError] = useState<string | null>(null)

  async function handleConfirm() {
    setStep('deleting')
    setError(null)
    try {
      await onDelete()
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
      setStep('idle')
    }
  }

  if (step === 'idle') {
    return (
      <div className="delete-cell">
        <button type="button" className="link-danger" aria-label={`Delete ${name}`} onClick={() => setStep('confirm')}>
          Delete
        </button>
        {error && (
          <div role="alert" className="error-text small">
            {error}
          </div>
        )}
      </div>
    )
  }

  return (
    <div className="delete-cell">
      <span className="small">Delete?</span>
      <button
        type="button"
        className="danger"
        aria-label={`Yes, delete ${name}`}
        disabled={step === 'deleting'}
        onClick={handleConfirm}
      >
        Yes
      </button>
      <button type="button" className="secondary" disabled={step === 'deleting'} onClick={() => setStep('idle')}>
        No
      </button>
    </div>
  )
}
