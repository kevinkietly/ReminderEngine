import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError, api } from '../api/client'
import type { Channel, ConditionType, FieldErrors } from '../api/types'
import { Field } from './Field'
import { fieldKeys, initialValues, toRequest, type FormValues } from './ruleForm'

const timeZones: string[] = typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : []

export function NewRulePage() {
  const navigate = useNavigate()
  const [values, setValues] = useState(initialValues)
  const [errors, setErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const set = <K extends keyof FormValues>(key: K, value: FormValues[K]) =>
    setValues((v) => ({ ...v, [key]: value }))

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setErrors({})
    setFormError(null)
    try {
      await api.createRule(toRequest(values))
      navigate('/rules')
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

  const otherErrors = Object.entries(errors)
    .filter(([key]) => !(fieldKeys as readonly string[]).includes(key))
    .flatMap(([, messages]) => messages)
  const usesField = values.conditionType !== 'OnFixedDate'

  return (
    <section>
      <header className="page-header">
        <h1>New rule</h1>
      </header>

      {/* noValidate: the API is the single source of truth for validation, and its messages are shown here. */}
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

        <Field id="name" label="Name" errors={errors}>
          <input value={values.name} onChange={(e) => set('name', e.target.value)} placeholder="Due in 3 days" />
        </Field>

        <fieldset>
          <legend>When</legend>
          <Field id="condition.type" label="Condition" errors={errors}>
            <select
              value={values.conditionType}
              onChange={(e) => set('conditionType', e.target.value as ConditionType)}
            >
              <option value="DaysBeforeDate">Days before a date on the item</option>
              <option value="DaysAfterDate">Days after a date on the item (overdue)</option>
              <option value="OnFixedDate">On a fixed date</option>
            </select>
          </Field>

          {usesField ? (
            <div className="row">
              <Field id="condition.days" label="Days" errors={errors}>
                <input
                  type="number"
                  min={0}
                  value={values.days}
                  onChange={(e) => set('days', e.target.value)}
                />
              </Field>
              <Field id="condition.field" label="Date field" hint="The item's date to count from" errors={errors}>
                <input value={values.field} onChange={(e) => set('field', e.target.value)} />
              </Field>
            </div>
          ) : (
            <Field id="condition.date" label="Date" errors={errors}>
              <input type="date" value={values.date} onChange={(e) => set('date', e.target.value)} />
            </Field>
          )}

          <div className="row">
            <Field id="sendAt" label="Send at" errors={errors}>
              <input type="time" value={values.sendAt} onChange={(e) => set('sendAt', e.target.value)} />
            </Field>
            <Field id="timeZoneId" label="Time zone" errors={errors}>
              <input
                list="time-zones"
                value={values.timeZoneId}
                onChange={(e) => set('timeZoneId', e.target.value)}
              />
            </Field>
          </div>
          <datalist id="time-zones">
            {timeZones.map((zone) => (
              <option key={zone} value={zone} />
            ))}
          </datalist>
        </fieldset>

        <fieldset>
          <legend>Do</legend>
          <Field id="action.channel" label="Channel" errors={errors}>
            <select value={values.channel} onChange={(e) => set('channel', e.target.value as Channel)}>
              <option value="Email">Email</option>
              <option value="Sms">SMS</option>
            </select>
          </Field>
          <Field
            id="action.template"
            label="Message"
            hint="Placeholders: {title}, {owner}, {fireDate}"
            errors={errors}
          >
            <textarea rows={3} value={values.template} onChange={(e) => set('template', e.target.value)} />
          </Field>
        </fieldset>

        <label className="checkbox">
          <input type="checkbox" checked={values.isEnabled} onChange={(e) => set('isEnabled', e.target.checked)} />
          Enabled
        </label>

        <div className="actions">
          <button type="submit" disabled={saving}>
            {saving ? 'Saving…' : 'Create rule'}
          </button>
          <Link to="/rules">Cancel</Link>
        </div>
      </form>
    </section>
  )
}
