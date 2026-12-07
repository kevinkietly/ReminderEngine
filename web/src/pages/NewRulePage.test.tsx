import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { describe, expect, it } from 'vitest'
import { aRule, mockFetch } from '../test/fakeApi'
import { NewRulePage } from './NewRulePage'

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/rules/new']}>
      <Routes>
        <Route path="/rules/new" element={<NewRulePage />} />
        <Route path="/rules" element={<p>Rules list</p>} />
      </Routes>
    </MemoryRouter>,
  )
}

function sentBody(fetchMock: ReturnType<typeof mockFetch>) {
  return JSON.parse(fetchMock.mock.calls[0][1]?.body as string)
}

describe('NewRulePage', () => {
  it('posts the rule and goes back to the list', async () => {
    const user = userEvent.setup()
    const fetchMock = mockFetch(201, aRule())
    renderPage()

    await user.type(screen.getByLabelText('Name'), 'Due in 3 days')
    await user.clear(screen.getByLabelText('Time zone'))
    await user.type(screen.getByLabelText('Time zone'), 'America/Vancouver')
    await user.click(screen.getByRole('button', { name: 'Create rule' }))

    expect(await screen.findByText('Rules list')).toBeInTheDocument()
    expect(fetchMock.mock.calls[0][0]).toBe('/api/rules')
    expect(sentBody(fetchMock)).toEqual({
      name: 'Due in 3 days',
      condition: { type: 'DaysBeforeDate', field: 'DueDate', days: 3 },
      action: { channel: 'Email', template: 'Hi {owner}, {title} is due on {fireDate}.' },
      timeZoneId: 'America/Vancouver',
      sendAt: '09:00:00',
      isEnabled: true,
    })
  })

  it('sends only a date for a fixed-date rule', async () => {
    const user = userEvent.setup()
    const fetchMock = mockFetch(201, aRule())
    renderPage()

    await user.selectOptions(screen.getByLabelText('Condition'), 'OnFixedDate')
    expect(screen.queryByLabelText('Days')).not.toBeInTheDocument()
    await user.type(screen.getByLabelText('Date'), '2027-03-31')
    await user.click(screen.getByRole('button', { name: 'Create rule' }))

    await screen.findByText('Rules list')
    expect(sentBody(fetchMock).condition).toEqual({ type: 'OnFixedDate', date: '2027-03-31' })
  })

  it('shows the API validation errors next to the matching fields', async () => {
    const user = userEvent.setup()
    mockFetch(400, {
      title: 'One or more validation errors occurred.',
      status: 400,
      errors: {
        name: ['Name is required.'],
        'condition.days': ['Days must be between 0 and 3650.'],
        timeZoneId: ["'Mars/Olympus_Mons' is not a known time zone."],
        condition: ['Something about the condition as a whole.'],
      },
    })
    renderPage()

    await user.click(screen.getByRole('button', { name: 'Create rule' }))

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Please fix the highlighted fields.')
    // A key that belongs to no single input is listed in the summary instead.
    expect(alert).toHaveTextContent('Something about the condition as a whole.')

    expect(screen.getByLabelText('Name')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Name')).toHaveAccessibleDescription('Name is required.')
    expect(screen.getByLabelText('Days')).toHaveAccessibleDescription('Days must be between 0 and 3650.')
    expect(screen.getByLabelText('Time zone')).toHaveAccessibleDescription("'Mars/Olympus_Mons' is not a known time zone.")
    expect(screen.getByLabelText('Date field')).not.toHaveAttribute('aria-invalid')
    // Still on the form, with what the user typed.
    expect(screen.getByRole('button', { name: 'Create rule' })).toBeEnabled()
  })
})
