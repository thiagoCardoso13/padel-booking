import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { availability, booking } from '../test/fixtures'
import { lucia, mockApi, renderApp, signIn } from '../test/utils'
import AvailabilityPage, { SlotGrid } from './AvailabilityPage'

const NOW = new Date('2027-02-17T12:00:00Z').getTime()

describe('SlotGrid', () => {
  it('has a button for every free slot and plain text for taken and past ones', () => {
    render_(NOW)
    expect(screen.getByRole('button', { name: 'Court 2, 09:00 to 10:30, €20.00' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Court 1, 18:00 to 19:30, €32.00' })).toBeEnabled()
    expect(screen.queryByRole('button', { name: /Court 1, 09:00/ })).not.toBeInTheDocument()
    expect(screen.getAllByText('Past').length).toBeGreaterThan(0) // 09:00 already started at noon UTC
  })

  it('shows Taken for a future slot someone else holds', () => {
    render_(new Date('2027-02-16T12:00:00Z').getTime())
    expect(screen.getByText('Taken')).toBeInTheDocument()
  })

  it('marks peak prices and reports the picked court and slot', async () => {
    const onPick = vi.fn()
    render_(NOW, onPick)

    const peak = screen.getByRole('button', { name: 'Court 2, 18:00 to 19:30, €32.00' })
    expect(peak).toHaveClass('cell-peak')
    expect(screen.getByRole('button', { name: 'Court 2, 09:00 to 10:30, €20.00' })).not.toHaveClass('cell-peak')
    await userEvent.click(peak)

    expect(onPick).toHaveBeenCalledWith(expect.objectContaining({ courtId: 'c2' }), expect.objectContaining({ start: '2027-02-17T17:00:00Z' }))
  })

  it('says so when the club is closed', () => {
    renderApp(<SlotGrid availability={{ date: '2027-02-17', courts: [{ courtId: 'c1', courtName: 'Court 1', slots: [] }] }} now={NOW} onPick={() => undefined} />)
    expect(screen.getByText('The club is closed that day.')).toBeInTheDocument()
  })

  function render_(now: number, onPick: () => void = () => undefined) {
    renderApp(<SlotGrid availability={availability} now={now} onPick={onPick} />)
  }
})

describe('AvailabilityPage', () => {
  const date = '2027-02-17'

  // The real page clamps the day to "today..today+28", so the tests use a day that is always inside it.
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Madrid' }).format(new Date())

  it('sends visitors who are not signed in to sign-in when they pick a slot', async () => {
    mockApi({ [`GET /api/availability?date=${today}`]: { json: { ...availability, date } } })
    renderApp(<AvailabilityPage />, { route: `/?date=${today}`, path: '/' })

    const future = await screen.findAllByRole('button', { name: /Court 2, 18:00/ })
    await userEvent.click(future[0])

    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/login'))
  })

  it('holds the slot for a signed-in player and opens the booking page', async () => {
    signIn(lucia)
    const api = mockApi({
      [`GET /api/availability?date=${today}`]: { json: { ...availability, date: today } },
      'POST /api/bookings': { status: 201, json: booking({ id: 'b-new' }) },
    })
    renderApp(<AvailabilityPage />, { route: `/?date=${today}`, path: '/' })

    await userEvent.click((await screen.findAllByRole('button', { name: /Court 2, 18:00/ }))[0])

    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent('/bookings/b-new'))
    expect(api.calls.find((c) => c.key === 'POST /api/bookings')?.body).toEqual({ courtId: 'c2', slotStart: '2027-02-17T17:00:00Z' })
  })

  it('tells the player when someone else got the slot first', async () => {
    signIn(lucia)
    mockApi({
      [`GET /api/availability?date=${today}`]: { json: { ...availability, date: today } },
      'POST /api/bookings': { status: 409, json: { title: 'Conflict', detail: 'That court is already booked or held at that time.', code: 'SlotTaken' } },
    })
    renderApp(<AvailabilityPage />, { route: `/?date=${today}`, path: '/' })

    await userEvent.click((await screen.findAllByRole('button', { name: /Court 2, 18:00/ }))[0])

    expect(await screen.findByRole('alert')).toHaveTextContent('already booked')
    expect(screen.getByTestId('where')).toHaveTextContent(`/?date=${today}`)
  })

  it('does not let the day go before today', async () => {
    mockApi({ [`GET /api/availability?date=${today}`]: { json: { ...availability, date: today } } })
    renderApp(<AvailabilityPage />, { route: '/?date=2020-01-01', path: '/' })

    expect(await screen.findByRole('button', { name: 'Previous day' })).toBeDisabled()
    expect(screen.getByLabelText('Day')).toHaveValue(today)
  })

})
