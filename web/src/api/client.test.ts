import { describe, expect, it, vi } from 'vitest'
import { mockFetch } from '../test/fakeApi'
import { ApiError, api } from './client'

describe('api client', () => {
  it('returns the parsed JSON on success', async () => {
    mockFetch(200, [{ id: 'a' }])

    await expect(api.listRules()).resolves.toEqual([{ id: 'a' }])
  })

  it('posts the rule as JSON', async () => {
    const fetchMock = mockFetch(201, { id: 'new' })

    await api.createRule({
      name: 'x',
      condition: { type: 'OnFixedDate', date: '2027-03-31' },
      action: { channel: 'Sms', template: 't' },
      timeZoneId: 'UTC',
      isEnabled: true,
    })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('/api/rules')
    expect(init?.method).toBe('POST')
    expect(new Headers(init?.headers).get('Content-Type')).toBe('application/json')
    expect(JSON.parse(init?.body as string)).toMatchObject({ condition: { type: 'OnFixedDate', date: '2027-03-31' } })
  })

  it('turns a 400 ValidationProblem into an ApiError with field errors', async () => {
    mockFetch(400, {
      title: 'One or more validation errors occurred.',
      status: 400,
      errors: { 'condition.days': ['Days must be between 0 and 3650.'] },
    })

    const error = await api.listRules().catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 400,
      message: 'One or more validation errors occurred.',
      fieldErrors: { 'condition.days': ['Days must be between 0 and 3650.'] },
    })
  })

  it('handles an error body that is not JSON', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response('Bad Gateway', { status: 502 }))

    await expect(api.listSends()).rejects.toMatchObject({ status: 502, message: 'Request failed with status 502.' })
  })

  it('explains when the API cannot be reached', async () => {
    vi.spyOn(globalThis, 'fetch').mockRejectedValue(new TypeError('Failed to fetch'))

    await expect(api.listRules()).rejects.toMatchObject({ status: 0, message: expect.stringContaining('Could not reach the API') })
  })

  it('sends DELETE and accepts an empty 204', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }))

    await expect(api.deleteItem('abc')).resolves.toBeUndefined()
    expect(fetchMock.mock.calls[0][0]).toBe('/api/items/abc')
    expect(fetchMock.mock.calls[0][1]?.method).toBe('DELETE')
  })
})
