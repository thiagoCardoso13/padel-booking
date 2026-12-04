import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, onSessionLost, request, tokenStore } from './client'
import { mockApi } from '../test/utils'

describe('api client', () => {
  beforeEach(() => sessionStorage.clear())
  afterEach(() => vi.unstubAllGlobals())

  it('sends the token as a bearer header and a JSON body', async () => {
    tokenStore.set('abc')
    const api = mockApi({ 'POST /api/bookings': { json: { id: 'b1' } } })

    await request('POST', '/bookings', { courtId: 'c1' })

    expect(api.calls[0].headers.Authorization).toBe('Bearer abc')
    expect(api.calls[0].headers['Content-Type']).toBe('application/json')
    expect(api.calls[0].body).toEqual({ courtId: 'c1' })
  })

  it('sends no credentials when nobody is signed in', async () => {
    const api = mockApi({ 'GET /api/courts': { json: [] } })

    await request('GET', '/courts')

    expect(api.calls[0].headers.Authorization).toBeUndefined()
  })

  it('turns a problem response into an ApiError with the code and field errors', async () => {
    mockApi({
      'POST /api/bookings': { status: 409, json: { title: 'Conflict', detail: 'That court is already booked.', code: 'SlotTaken' } },
      'POST /api/auth/register': { status: 400, json: { title: 'Bad', errors: { Email: ['Invalid'] } } },
    })

    const taken = await request('POST', '/bookings', {}).catch((e: unknown) => e)
    const invalid = await request('POST', '/auth/register', {}).catch((e: unknown) => e)

    expect(taken).toBeInstanceOf(ApiError)
    expect(taken).toMatchObject({ status: 409, code: 'SlotTaken', message: 'That court is already booked.' })
    expect(invalid).toMatchObject({ status: 400, errors: { Email: ['Invalid'] } })
  })

  it('explains a rate limit even when the server sends no body', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 429 })))

    await expect(request('POST', '/auth/login', {})).rejects.toMatchObject({ status: 429, message: expect.stringContaining('Too many') })
  })

  it('reports an unreachable server in plain words', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new TypeError('network down') }))

    await expect(request('GET', '/courts')).rejects.toMatchObject({ status: 0, message: expect.stringContaining('Cannot reach') })
  })

  it('announces a lost session only when a token was actually sent', async () => {
    const lost = vi.fn()
    const off = onSessionLost(lost)
    mockApi({ 'GET /api/me': { status: 401, json: { title: 'Unauthorized' } } })

    await request('GET', '/me').catch(() => undefined) // no token: a plain refusal (wrong password, say)
    expect(lost).not.toHaveBeenCalled()

    tokenStore.set('old-token')
    await request('GET', '/me').catch(() => undefined)
    expect(lost).toHaveBeenCalledTimes(1)
    off()
  })
})
