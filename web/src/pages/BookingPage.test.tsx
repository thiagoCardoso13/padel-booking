import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { booking, courts, match } from '../test/fixtures'
import { lucia, mockApi, renderApp, signIn } from '../test/utils'
import BookingPage from './BookingPage'

const open = (routes: Parameters<typeof mockApi>[0]) => {
  signIn(lucia)
  const api = mockApi({ 'GET /api/courts': { json: courts }, 'GET /api/me/matches': { json: [] }, ...routes })
  renderApp(<BookingPage />, { route: '/bookings/b1', path: '/bookings/:id' })
  return api
}

describe('BookingPage', () => {
  it('shows the countdown and confirms a held slot', async () => {
    const api = open({
      'GET /api/bookings/b1': { json: booking() },
      'POST /api/bookings/b1/confirm': { json: booking({ status: 'Confirmed', heldUntil: undefined }) },
    })

    expect(await screen.findByRole('timer')).toHaveTextContent(/Held for you: 0?9:/)
    await userEvent.click(screen.getByRole('button', { name: 'Confirm booking' }))

    await waitFor(() => expect(api.count('POST /api/bookings/b1/confirm')).toBe(1))
  })

  it('treats a hold whose time ran out as expired and offers another slot', async () => {
    open({ 'GET /api/bookings/b1': { json: booking({ heldUntil: new Date(Date.now() - 1000).toISOString() }) } })

    expect(await screen.findByText(/hold has run out/i)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Confirm booking' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Pick another slot' })).toHaveAttribute('href', '/')
  })

  it('shows the server message when confirming fails', async () => {
    open({
      'GET /api/bookings/b1': { json: booking() },
      'POST /api/bookings/b1/confirm': { status: 409, json: { title: 'Conflict', detail: 'The hold has expired.', code: 'HoldExpired' } },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Confirm booking' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('The hold has expired.')
  })

  it('asks twice before cancelling a confirmed booking', async () => {
    const api = open({
      'GET /api/bookings/b1': { json: booking({ status: 'Confirmed', heldUntil: undefined }) },
      'POST /api/bookings/b1/cancel': { json: booking({ status: 'Cancelled', heldUntil: undefined }) },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Cancel booking' }))
    expect(api.count('POST /api/bookings/b1/cancel')).toBe(0)

    await userEvent.click(screen.getByRole('button', { name: 'Keep it' }))
    expect(screen.getByRole('button', { name: 'Cancel booking' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Cancel booking' }))
    await userEvent.click(screen.getByRole('button', { name: 'Yes, cancel' }))
    await waitFor(() => expect(api.count('POST /api/bookings/b1/cancel')).toBe(1))
  })

  it('publishes a match for a confirmed booking with the chosen level range', async () => {
    const api = open({
      'GET /api/bookings/b1': { json: booking({ status: 'Confirmed', heldUntil: undefined }) },
      'POST /api/bookings/b1/match': { status: 201, json: match({ bookingId: 'b1', organizedByMe: true, joined: true }) },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Publish match' }))

    await waitFor(() => expect(api.count('POST /api/bookings/b1/match')).toBe(1))
    // Lucia is level 4, so the default range is 3.0 to 5.0.
    expect(api.calls.find((c) => c.key === 'POST /api/bookings/b1/match')?.body).toEqual({ levelFrom: 3, levelTo: 5 })
  })

  it('shows the match instead of the form once one is published', async () => {
    open({
      'GET /api/bookings/b1': { json: booking({ status: 'Confirmed', heldUntil: undefined }) },
      'GET /api/me/matches': { json: [match({ bookingId: 'b1', organizedByMe: true, joined: true })] },
    })

    expect(await screen.findByText(/2 of 4 players/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Publish match' })).not.toBeInTheDocument()
  })

  it('reports a booking that cannot be found', async () => {
    open({ 'GET /api/bookings/b1': { status: 404, json: { title: 'Not found', detail: 'Booking not found.', code: 'BookingNotFound' } } })

    expect(await screen.findByRole('alert')).toHaveTextContent('Booking not found.')
  })
})
