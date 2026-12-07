import type { FieldErrors, ItemRequest } from '../api/types'

// Form state for a new item and the mapping from it to the API request, kept apart from the
// component so it can be unit tested on its own.

export interface DateRow {
  field: string
  date: string
}

export interface ItemFormValues {
  title: string
  ownerName: string
  ownerEmail: string
  ownerPhone: string
  dates: DateRow[]
}

export const initialItemValues: ItemFormValues = {
  title: '',
  ownerName: '',
  ownerEmail: '',
  ownerPhone: '',
  dates: [{ field: 'DueDate', date: '' }],
}

/** The API's error key for a date row: "dates.DueDate". */
export const dateErrorKey = (row: DateRow) => `dates.${row.field.trim()}`

/**
 * The two checks the API can't make. Dates are sent as a JSON object, so two rows with the same name
 * would silently collapse into one, and an empty date can't be read as a date at all, which the API
 * would reject as an unreadable body rather than naming the row. Everything else is left to the API.
 */
export function checkDates(rows: DateRow[]): FieldErrors {
  const errors: FieldErrors = {}
  const seen = new Set<string>()
  for (const row of usedRows(rows)) {
    const key = dateErrorKey(row)
    if (seen.has(row.field.trim())) {
      errors[key] = ['Each date needs a different name.']
    } else if (row.date === '') {
      errors[key] = ['Pick a date, or clear the name to leave this row out.']
    }
    seen.add(row.field.trim())
  }
  return errors
}

/** Builds the request body. Rows left completely empty are skipped, as are empty email and phone. */
export function toItemRequest(values: ItemFormValues): ItemRequest {
  return {
    title: values.title,
    owner: {
      name: values.ownerName,
      email: values.ownerEmail.trim() || undefined,
      phone: values.ownerPhone.trim() || undefined,
    },
    dates: Object.fromEntries(usedRows(values.dates).map((row) => [row.field.trim(), row.date])),
  }
}

const usedRows = (rows: DateRow[]) => rows.filter((row) => row.field.trim() !== '' || row.date !== '')
