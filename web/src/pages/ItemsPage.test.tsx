import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import { anItem, mockFetch } from '../test/fakeApi'
import { ItemsPage } from './ItemsPage'

function renderPage() {
  return render(
    <MemoryRouter>
      <ItemsPage />
    </MemoryRouter>,
  )
}

describe('ItemsPage', () => {
  it('lists items with their owner and every date', async () => {
    mockFetch(200, [
      anItem({
        owner: { name: 'Test Owner', email: null, phone: '+15555550100' },
        dates: { DueDate: '2027-01-15', StartDate: '2026-12-01' },
      }),
    ])

    renderPage()

    const row = (await screen.findByText('Renew test certificate')).closest('tr')!
    expect(within(row).getByText('Test Owner')).toBeInTheDocument()
    expect(within(row).getByText('+15555550100')).toBeInTheDocument()
    expect(row).toHaveTextContent('DueDate: 2027-01-15')
    expect(row).toHaveTextContent('StartDate: 2026-12-01')
  })

  it('shows an empty state with a link to add an item', async () => {
    mockFetch(200, [])

    renderPage()

    expect(await screen.findByRole('link', { name: 'Add the first one' })).toHaveAttribute('href', '/items/new')
  })
})
