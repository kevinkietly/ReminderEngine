import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import { aRule, mockFetch } from '../test/fakeApi'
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
    expect(within(second).getByText('Sms')).toBeInTheDocument()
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
})
