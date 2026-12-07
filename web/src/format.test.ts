import { describe, expect, it } from 'vitest'
import type { Condition } from './api/types'
import { describeCondition, formatTime } from './format'

const condition = (c: Partial<Condition>): Condition => ({ type: 'DaysBeforeDate', field: 'DueDate', days: 3, date: null, ...c })

describe('describeCondition', () => {
  it.each([
    [condition({}), '3 days before DueDate'],
    [condition({ days: 1 }), '1 day before DueDate'],
    [condition({ days: 0 }), 'on the day of DueDate'],
    [condition({ type: 'DaysAfterDate', days: 2 }), '2 days after DueDate'],
    [condition({ type: 'OnFixedDate', field: null, days: null, date: '2027-03-31' }), 'on 2027-03-31'],
  ])('%o reads as "%s"', (input, expected) => {
    expect(describeCondition(input)).toBe(expected)
  })
})

describe('formatTime', () => {
  it('drops the seconds', () => {
    expect(formatTime('09:00:00')).toBe('09:00')
  })
})
