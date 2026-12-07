import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError, api } from '../api/client'
import type { FieldErrors } from '../api/types'
import { Field } from './Field'
import { checkDates, dateErrorKey, initialItemValues, toItemRequest, type DateRow, type ItemFormValues } from './itemForm'

// API error keys that belong to one input; any other key is shown in the summary at the top.
const fixedKeys = ['title', 'owner.name', 'owner.email', 'owner.phone']

export function NewItemPage() {
  const navigate = useNavigate()
  const [values, setValues] = useState(initialItemValues)
  const [errors, setErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const set = <K extends keyof ItemFormValues>(key: K, value: ItemFormValues[K]) =>
    setValues((v) => ({ ...v, [key]: value }))

  const setRow = (index: number, change: Partial<DateRow>) =>
    set(
      'dates',
      values.dates.map((row, i) => (i === index ? { ...row, ...change } : row)),
    )

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setErrors({})
    setFormError(null)

    const dateErrors = checkDates(values.dates)
    if (Object.keys(dateErrors).length > 0) {
      setErrors(dateErrors)
      setFormError('Please fix the highlighted fields.')
      return
    }

    setSaving(true)
    try {
      await api.createItem(toItemRequest(values))
      navigate('/items')
    } catch (error) {
      if (error instanceof ApiError && Object.keys(error.fieldErrors).length > 0) {
        setErrors(error.fieldErrors)
        setFormError('Please fix the highlighted fields.')
      } else {
        setFormError(error instanceof Error ? error.message : String(error))
      }
      setSaving(false)
    }
  }

  const rowKeys = values.dates.map(dateErrorKey)
  const otherErrors = Object.entries(errors)
    .filter(([key]) => !fixedKeys.includes(key) && !rowKeys.includes(key))
    .flatMap(([, messages]) => messages)

  return (
    <section>
      <header className="page-header">
        <h1>New item</h1>
      </header>

      <form className="rule-form" onSubmit={handleSubmit} noValidate>
        {formError && (
          <div role="alert" className="error-box">
            <p>{formError}</p>
            {otherErrors.length > 0 && (
              <ul>
                {otherErrors.map((message) => (
                  <li key={message}>{message}</li>
                ))}
              </ul>
            )}
          </div>
        )}

        <Field id="title" label="Title" errors={errors}>
          <input value={values.title} onChange={(e) => set('title', e.target.value)} placeholder="Renew test certificate" />
        </Field>

        <fieldset>
          <legend>Owner</legend>
          <Field id="owner.name" label="Name" errors={errors}>
            <input value={values.ownerName} onChange={(e) => set('ownerName', e.target.value)} />
          </Field>
          <div className="row">
            <Field id="owner.email" label="Email" hint="Needed for Email rules" errors={errors}>
              <input
                type="email"
                value={values.ownerEmail}
                onChange={(e) => set('ownerEmail', e.target.value)}
                placeholder="owner@example.com"
              />
            </Field>
            <Field id="owner.phone" label="Phone" hint="Needed for SMS rules, like +15555550100" errors={errors}>
              <input
                type="tel"
                value={values.ownerPhone}
                onChange={(e) => set('ownerPhone', e.target.value)}
              />
            </Field>
          </div>
        </fieldset>

        <fieldset>
          <legend>Dates</legend>
          <p className="muted small">
            Rules count from these by name, so a rule on "DueDate" needs a date called DueDate here.
          </p>
          {values.dates.map((row, index) => (
            <div className="row date-row" key={index}>
              <Field id={`date-name-${index}`} label="Date name" errors={errors} errorKey={dateErrorKey(row)}>
                <input value={row.field} onChange={(e) => setRow(index, { field: e.target.value })} />
              </Field>
              <div className="date-input">
                <Field id={`date-value-${index}`} label="Date" errors={{}}>
                  <input type="date" value={row.date} onChange={(e) => setRow(index, { date: e.target.value })} />
                </Field>
                {values.dates.length > 1 && (
                  <button
                    type="button"
                    className="secondary"
                    aria-label={`Remove date ${index + 1}`}
                    onClick={() => set('dates', values.dates.filter((_, i) => i !== index))}
                  >
                    Remove
                  </button>
                )}
              </div>
            </div>
          ))}
          <div>
            <button type="button" className="secondary" onClick={() => set('dates', [...values.dates, { field: '', date: '' }])}>
              Add another date
            </button>
          </div>
        </fieldset>

        <div className="actions">
          <button type="submit" disabled={saving}>
            {saving ? 'Saving…' : 'Create item'}
          </button>
          <Link to="/items">Cancel</Link>
        </div>
      </form>
    </section>
  )
}
