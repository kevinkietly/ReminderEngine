import type { Channel, ConditionType, RuleRequest } from '../api/types'

// Form state and the mapping from it to the API request, kept apart from the component so it can be
// unit tested on its own.

export interface FormValues {
  name: string
  conditionType: ConditionType
  field: string
  days: string
  date: string
  channel: Channel
  template: string
  timeZoneId: string
  sendAt: string
  isEnabled: boolean
}

export const initialValues: FormValues = {
  name: '',
  conditionType: 'DaysBeforeDate',
  field: 'DueDate',
  days: '3',
  date: '',
  channel: 'Email',
  template: 'Hi {owner}, {title} is due on {fireDate}.',
  timeZoneId: Intl.DateTimeFormat().resolvedOptions().timeZone,
  sendAt: '09:00',
  isEnabled: true,
}

// The API names its errors by JSON path. These are the paths that belong to one input; any other
// key (such as "condition" or "body") is shown in the summary at the top of the form.
export const fieldKeys = [
  'name',
  'condition.type',
  'condition.field',
  'condition.days',
  'condition.date',
  'action.channel',
  'action.template',
  'timeZoneId',
  'sendAt',
] as const

/** Builds the request body, sending only the condition fields that the chosen type uses. */
export function toRequest(values: FormValues): RuleRequest {
  const usesField = values.conditionType !== 'OnFixedDate'
  const days = values.days.trim() === '' ? undefined : Number(values.days)
  return {
    name: values.name,
    condition: usesField
      ? { type: values.conditionType, field: values.field, days }
      : { type: values.conditionType, date: values.date || undefined },
    action: { channel: values.channel, template: values.template },
    timeZoneId: values.timeZoneId.trim(),
    // <input type="time"> gives "09:00"; the API's TimeOnly wants "09:00:00".
    sendAt: values.sendAt ? `${values.sendAt}:00` : undefined,
    isEnabled: values.isEnabled,
  }
}
