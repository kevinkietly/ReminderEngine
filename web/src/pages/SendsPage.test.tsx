import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { aSend, mockFetch } from '../test/fakeApi'
import { SendsPage } from './SendsPage'

describe('SendsPage', () => {
  it('shows each send with a readable status, and errors for failed ones', async () => {
    mockFetch(200, [
      aSend(),
      aSend({
        id: 'failed',
        itemTitle: 'Synthetic dentist appointment',
        channel: 'Sms',
        recipient: '+15555550100',
        status: 'Failed',
        attempts: 3,
        lastError: 'Twilio error 21608: unverified number.',
        sentUtc: null,
      }),
      aSend({ id: 'dry', itemTitle: 'Dry run item', status: 'DryRun' }),
    ])

    render(<SendsPage />)

    const sent = (await screen.findByText('Renew test certificate')).closest('tr')!
    expect(within(sent).getByText('Sent')).toBeInTheDocument()
    expect(within(sent).getByText('owner@example.com')).toBeInTheDocument()

    const failed = screen.getByText('Synthetic dentist appointment').closest('tr')!
    expect(within(failed).getByText('Failed')).toBeInTheDocument()
    expect(within(failed).getByText('3 attempts')).toBeInTheDocument()
    expect(within(failed).getByText('Twilio error 21608: unverified number.')).toBeInTheDocument()

    const dry = screen.getByText('Dry run item').closest('tr')!
    expect(within(dry).getByText('Dry run')).toBeInTheDocument()
  })

  it('asks for the last 100 sends', async () => {
    const fetchMock = mockFetch(200, [])

    render(<SendsPage />)

    expect(await screen.findByText(/Nothing sent yet/)).toBeInTheDocument()
    expect(fetchMock.mock.calls[0][0]).toBe('/api/sends?limit=100')
  })
})
