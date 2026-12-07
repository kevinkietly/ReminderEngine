import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import { aRule, mockFetch, mockFetchSequence } from '../test/fakeApi'
import { RulesPage } from './RulesPage'

function renderPage() {
  return render(
    <MemoryRouter>
      <RulesPage />
    </MemoryRouter>,
  )
}

describe('RulesPage', () => {
  it('lists rules with their condition in plain words', async () => {
    mockFetch(200, [
      aRule(),
      aRule({
        id: 'b',
        name: 'Quarter-end review',
        isEnabled: false,
        condition: { type: 'OnFixedDate', field: null, days: null, date: '2027-03-31' },
        action: { channel: 'Sms', template: 'Quarter-end review today.' },
      }),
    ])

    renderPage()

    const first = (await screen.findByText('Due in 3 days')).closest('tr')!
    expect(within(first).getByText('3 days before DueDate')).toBeInTheDocument()
    expect(within(first).getByText('Enabled')).toBeInTheDocument()
    expect(within(first).getByText('09:00')).toBeInTheDocument()

    const second = screen.getByText('Quarter-end review').closest('tr')!
    expect(within(second).getByText('on 2027-03-31')).toBeInTheDocument()
    expect(within(second).getByText('SMS')).toBeInTheDocument()
    expect(within(second).getByText('Disabled')).toBeInTheDocument()
  })

  it('shows an empty state with a link to create a rule', async () => {
    mockFetch(200, [])

    renderPage()

    expect(await screen.findByText(/No rules yet/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Create the first one' })).toHaveAttribute('href', '/rules/new')
  })

  it('shows the error when the API fails', async () => {
    mockFetch(500, { title: 'An error occurred while processing your request.' })

    renderPage()

    expect(await screen.findByRole('alert')).toHaveTextContent('An error occurred while processing your request.')
  })

  it('deletes a rule after a second click, then reloads the list', async () => {
    const user = userEvent.setup()
    const other = aRule({ id: 'other', name: 'Overdue by a day' })
    const fetchMock = mockFetchSequence([200, [aRule(), other]], [204, null], [200, [other]])
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'Delete Due in 3 days' }))
    expect(fetchMock).toHaveBeenCalledTimes(1) // asking, not deleting yet
    await user.click(screen.getByRole('button', { name: 'Yes, delete Due in 3 days' }))

    expect(await screen.findByText('Overdue by a day')).toBeInTheDocument()
    expect(screen.queryByText('Due in 3 days')).not.toBeInTheDocument()
    expect(fetchMock.mock.calls[1][0]).toBe('/api/rules/11111111-1111-1111-1111-111111111111')
    expect(fetchMock.mock.calls[1][1]?.method).toBe('DELETE')
  })

  it('can back out of a delete', async () => {
    const user = userEvent.setup()
    const fetchMock = mockFetch(200, [aRule()])
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'Delete Due in 3 days' }))
    await user.click(screen.getByRole('button', { name: 'No' }))

    expect(screen.getByRole('button', { name: 'Delete Due in 3 days' })).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })
})
