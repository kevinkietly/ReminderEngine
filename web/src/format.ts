import type { Channel, Condition } from './api/types'

/** "3 days before DueDate", "on the day of DueDate", "1 day after DueDate", "on 2027-03-31". */
export function describeCondition(condition: Condition): string {
  if (condition.type === 'OnFixedDate') {
    return `on ${condition.date}`
  }

  const days = condition.days ?? 0
  const field = condition.field ?? '?'
  if (days === 0) {
    return `on the day of ${field}`
  }

  const unit = days === 1 ? 'day' : 'days'
  const direction = condition.type === 'DaysBeforeDate' ? 'before' : 'after'
  return `${days} ${unit} ${direction} ${field}`
}

/** "09:00:00" -> "09:00". */
export function formatTime(time: string): string {
  return time.slice(0, 5)
}

/** An instant from the API, shown in the viewer's own time zone, for example "Jan 15, 2027, 9:00 AM". */
export function formatInstant(iso: string | null): string {
  if (!iso) {
    return ''
  }
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
}

/** "Email" or "SMS". */
export function formatChannel(channel: Channel): string {
  return channel === 'Sms' ? 'SMS' : channel
}
