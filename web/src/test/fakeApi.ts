import { vi } from 'vitest'
import type { Item, Rule, Send } from '../api/types'

/** Replaces window.fetch with a fake that answers with the given status and JSON body. */
export function mockFetch(status: number, body: unknown) {
  return vi.spyOn(globalThis, 'fetch').mockResolvedValue(
    new Response(JSON.stringify(body), {
      status,
      headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json' },
    }),
  )
}

/** Like mockFetch, but answers each call in turn with the next [status, body]. 204 has no body. */
export function mockFetchSequence(...responses: [number, unknown][]) {
  const spy = vi.spyOn(globalThis, 'fetch')
  for (const [status, body] of responses) {
    spy.mockResolvedValueOnce(
      new Response(status === 204 ? null : JSON.stringify(body), {
        status,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
  }
  return spy
}

// Synthetic test data, shaped like the API's JSON.

export function aRule(overrides: Partial<Rule> = {}): Rule {
  return {
    id: '11111111-1111-1111-1111-111111111111',
    name: 'Due in 3 days',
    isEnabled: true,
    timeZoneId: 'America/Vancouver',
    sendAt: '09:00:00',
    condition: { type: 'DaysBeforeDate', field: 'DueDate', days: 3, date: null },
    action: { channel: 'Email', template: 'Reminder: {title} is due soon.' },
    createdUtc: '2027-01-01T00:00:00+00:00',
    updatedUtc: '2027-01-01T00:00:00+00:00',
    ...overrides,
  }
}

export function aSend(overrides: Partial<Send> = {}): Send {
  return {
    id: '22222222-2222-2222-2222-222222222222',
    ruleId: '11111111-1111-1111-1111-111111111111',
    ruleName: 'Due in 3 days',
    itemId: '33333333-3333-3333-3333-333333333333',
    itemTitle: 'Renew test certificate',
    fireDate: '2027-01-12',
    dueAtUtc: '2027-01-12T17:00:00+00:00',
    channel: 'Email',
    recipient: 'owner@example.com',
    subject: 'Reminder: Renew test certificate',
    body: 'Reminder: Renew test certificate is due soon.',
    status: 'Sent',
    attempts: 1,
    claimedBy: 'worker-1',
    lastError: null,
    providerMessageId: null,
    createdUtc: '2027-01-12T17:00:05+00:00',
    updatedUtc: '2027-01-12T17:00:06+00:00',
    sentUtc: '2027-01-12T17:00:06+00:00',
    ...overrides,
  }
}

export function anItem(overrides: Partial<Item> = {}): Item {
  return {
    id: '33333333-3333-3333-3333-333333333333',
    title: 'Renew test certificate',
    owner: { name: 'Test Owner', email: 'owner@example.com', phone: null },
    dates: { DueDate: '2027-01-15' },
    createdUtc: '2027-01-01T00:00:00+00:00',
    ...overrides,
  }
}
