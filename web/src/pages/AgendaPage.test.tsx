import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { AgendaEntry } from '../api/types'
import { lucia, mockApi, owner, renderApp, signIn } from '../test/utils'
import AgendaPage, { AgendaRow } from './AgendaPage'

const entry: AgendaEntry = {
  bookingId: 'b1',
  courtId: 'c1',
  courtName: 'Court 1',
  playerName: 'Lucia Ferrer',
  slotStart: '2027-02-17T17:00:00Z',
  slotEnd: '2027-02-17T18:30:00Z',
  priceCents: 3200,
  status: 'Confirmed',
}

describe('AgendaRow', () => {
  it('needs a second click before cancelling, and Keep backs out', async () => {
    const onCancel = vi.fn()
    renderApp(<ul><AgendaRow entry={entry} onCancel={onCancel} busy={false} /></ul>)

    await userEvent.click(screen.getByRole('button', { name: /^Cancel Court 1/ }))
    expect(onCancel).not.toHaveBeenCalled()

    await userEvent.click(screen.getByRole('button', { name: 'Keep' }))
    expect(screen.queryByRole('button', { name: 'Confirm cancel' })).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /^Cancel Court 1/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Confirm cancel' }))
    expect(onCancel).toHaveBeenCalledExactlyOnceWith('b1')
  })
})

describe('AgendaPage', () => {
  it('is closed to players and does not even ask the server', () => {
    signIn(lucia)
    const api = mockApi({})
    renderApp(<AgendaPage />, { route: '/owner', path: '/owner' })

    expect(screen.getByRole('alert')).toHaveTextContent('for the club owner')
    expect(api.calls).toHaveLength(0)
  })

  it('shows the owner the day and cancels a booking', async () => {
    signIn(owner)
    const api = mockApi({
      '/owner/agenda': { json: {} },
      'POST /api/bookings/b1/cancel': { json: { ...entry, status: 'Cancelled' } },
    })
    // The agenda key carries today's date, so answer by prefix.
    api.fetchMock.mockImplementation(async (input, init) => {
      const url = String(input)
      if (url.startsWith('/api/owner/agenda')) return Response.json({ date: 'x', entries: [entry] })
      if (url.endsWith('/cancel')) return Response.json({})
      throw new Error(`unexpected ${init?.method} ${url}`)
    })
    renderApp(<AgendaPage />, { route: '/owner', path: '/owner' })

    expect(await screen.findByText(/Lucia Ferrer/)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /^Cancel Court 1/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Confirm cancel' }))

    await waitFor(() => expect(api.fetchMock.mock.calls.some(([u]) => String(u) === '/api/bookings/b1/cancel')).toBe(true))
  })

  it('says when nothing is booked', async () => {
    signIn(owner)
    const api = mockApi({})
    api.fetchMock.mockImplementation(async () => Response.json({ date: 'x', entries: [] }))
    renderApp(<AgendaPage />, { route: '/owner', path: '/owner' })

    expect(await screen.findByText('Nothing booked that day.')).toBeInTheDocument()
  })
})
