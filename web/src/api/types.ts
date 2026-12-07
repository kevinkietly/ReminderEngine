// TypeScript mirrors of the API contracts in src/ReminderEngine.Api/Contracts.
// Dates come over the wire as ISO strings: DateOnly is "2027-01-15", TimeOnly is "09:00:00",
// DateTimeOffset is "2027-01-15T17:00:00+00:00".

export type ConditionType = 'DaysBeforeDate' | 'DaysAfterDate' | 'OnFixedDate'
export type Channel = 'Email' | 'Sms'
export type SendStatus = 'Claimed' | 'Sent' | 'WillRetry' | 'Failed' | 'DryRun' | 'NoAddress'

export interface Condition {
  type: ConditionType
  field: string | null
  days: number | null
  date: string | null
}

export interface Rule {
  id: string
  name: string
  isEnabled: boolean
  timeZoneId: string
  sendAt: string
  condition: Condition
  action: { channel: Channel; template: string }
  createdUtc: string
  updatedUtc: string
}

/** Body of POST /api/rules. Optional fields are left out of the JSON when undefined. */
export interface RuleRequest {
  name: string
  condition: { type: ConditionType; field?: string; days?: number; date?: string }
  action: { channel: Channel; template: string }
  timeZoneId: string
  sendAt?: string
  isEnabled: boolean
}

export interface Owner {
  name: string
  email: string | null
  phone: string | null
}

/** A thing with dates that rules look at, for example a certificate with a DueDate. */
export interface Item {
  id: string
  title: string
  owner: Owner
  /** Date field name to date, for example { "DueDate": "2027-01-15" }. */
  dates: Record<string, string>
  createdUtc: string
}

/** Body of POST /api/items. Email and phone are optional; phone is E.164, like +15555550100. */
export interface ItemRequest {
  title: string
  owner: { name: string; email?: string; phone?: string }
  dates: Record<string, string>
}

/** One row of GET /api/sends, the sent-messages log. */
export interface Send {
  id: string
  ruleId: string
  ruleName: string
  itemId: string
  itemTitle: string
  fireDate: string
  dueAtUtc: string
  channel: Channel
  recipient: string | null
  subject: string
  body: string
  status: SendStatus
  attempts: number
  claimedBy: string
  lastError: string | null
  providerMessageId: string | null
  createdUtc: string
  updatedUtc: string
  sentUtc: string | null
}

/** Field errors from a 400 ValidationProblem, keyed by JSON path such as "condition.days". */
export type FieldErrors = Record<string, string[]>
