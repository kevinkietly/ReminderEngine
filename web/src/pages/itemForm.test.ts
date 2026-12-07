import { describe, expect, it } from 'vitest'
import { checkDates, toItemRequest } from './itemForm'

describe('checkDates', () => {
  it('flags a second row with the same name', () => {
    expect(
      checkDates([
        { field: 'DueDate', date: '2027-01-15' },
        { field: 'DueDate ', date: '2027-02-01' },
      ]),
    ).toEqual({ 'dates.DueDate': ['Each date needs a different name.'] })
  })

  it('ignores rows left completely empty', () => {
    expect(checkDates([{ field: '', date: '' }])).toEqual({})
  })
})

describe('toItemRequest', () => {
  it('skips empty rows and trims names', () => {
    const request = toItemRequest({
      title: 't',
      ownerName: 'n',
      ownerEmail: ' ',
      ownerPhone: '',
      dates: [
        { field: ' DueDate ', date: '2027-01-15' },
        { field: '', date: '' },
      ],
    })

    expect(request).toEqual({ title: 't', owner: { name: 'n' }, dates: { DueDate: '2027-01-15' } })
  })
})
