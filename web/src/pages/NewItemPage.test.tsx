import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { anItem, mockFetch } from '../test/fakeApi'
import { NewItemPage } from './NewItemPage'

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/items/new']}>
      <Routes>
        <Route path="/items/new" element={<NewItemPage />} />
        <Route path="/items" element={<p>Items list</p>} />
      </Routes>
    </MemoryRouter>,
  )
}

describe('NewItemPage', () => {
  it('posts the item with its dates and goes back to the list', async () => {
    const user = userEvent.setup()
    const fetchMock = mockFetch(201, anItem())
    renderPage()

    await user.type(screen.getByLabelText('Title'), 'Renew test certificate')
    await user.type(screen.getByLabelText('Name'), 'Test Owner')
    await user.type(screen.getByLabelText('Email'), 'owner@example.com')
    await user.type(screen.getAllByLabelText('Date')[0], '2027-01-15')
    await user.click(screen.getByRole('button', { name: 'Add another date' }))
    await user.type(screen.getAllByLabelText('Date name')[1], 'StartDate')
    await user.type(screen.getAllByLabelText('Date')[1], '2026-12-01')
    await user.click(screen.getByRole('button', { name: 'Create item' }))

    expect(await screen.findByText('Items list')).toBeInTheDocument()
    expect(fetchMock.mock.calls[0][0]).toBe('/api/items')
    // Phone was left empty, so it is left out rather than sent as "".
    expect(JSON.parse(fetchMock.mock.calls[0][1]?.body as string)).toEqual({
      title: 'Renew test certificate',
      owner: { name: 'Test Owner', email: 'owner@example.com' },
      dates: { DueDate: '2027-01-15', StartDate: '2026-12-01' },
    })
  })

  it('catches a named date with no day picked before calling the API', async () => {
    const user = userEvent.setup()
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    renderPage()

    await user.click(screen.getByRole('button', { name: 'Create item' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Please fix the highlighted fields.')
    expect(screen.getByLabelText('Date name')).toHaveAccessibleDescription(/Pick a date/)
    expect(fetchSpy).not.toHaveBeenCalled()
  })

  it('shows the API validation errors next to the matching fields', async () => {
    const user = userEvent.setup()
    mockFetch(400, {
      title: 'One or more validation errors occurred.',
      status: 400,
      errors: {
        title: ['This field is required.'],
        'owner.phone': ['Phone must be in E.164 form, for example +15555550100.'],
        'dates.Due1Date!': ['Field names start with a letter and use letters and digits only, at most 64 characters.'],
      },
    })
    renderPage()

    await user.clear(screen.getByLabelText('Date name'))
    await user.type(screen.getByLabelText('Date name'), 'Due1Date!')
    await user.type(screen.getByLabelText('Date'), '2027-01-15')
    await user.click(screen.getByRole('button', { name: 'Create item' }))

    await screen.findByRole('alert')
    expect(screen.getByLabelText('Title')).toHaveAccessibleDescription('This field is required.')
    expect(screen.getByLabelText('Phone')).toHaveAccessibleDescription(/E\.164/)
    expect(screen.getByLabelText('Date name')).toHaveAccessibleDescription(/start with a letter/)
  })
})
