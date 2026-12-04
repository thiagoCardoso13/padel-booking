import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useBooking, useBookingAction, useCourts, useMyMatches, usePublishMatch } from '../api/queries'
import type { Booking } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { Countdown, ErrorBanner, Loading, StatusBadge } from '../components/ui'
import { formatDay, formatEuro, formatRange } from '../lib/time'
import { useSecondsLeft } from '../lib/useNow'

const LEVELS = Array.from({ length: 13 }, (_, i) => 1 + i * 0.5)

function PublishMatchForm({ booking }: { booking: Booking }) {
  const { player } = useAuth()
  const publish = usePublishMatch()
  const mine = player?.level ?? 3
  const [from, setFrom] = useState(Math.max(1, mine - 1))
  const [to, setTo] = useState(Math.min(7, mine + 1))

  function submit(event: FormEvent) {
    event.preventDefault()
    publish.mutate({ bookingId: booking.id, levelFrom: from, levelTo: to })
  }

  return (
    <form onSubmit={submit} className="card">
      <h2>Open this court to other players</h2>
      <p className="muted">Publish a match: up to 4 play and split the price. If it is not full 12 hours before, the court is released.</p>
      <div className="row">
        <label>
          Level from
          <select value={from} onChange={(e) => setFrom(Number(e.target.value))}>
            {LEVELS.map((l) => <option key={l} value={l}>{l.toFixed(1)}</option>)}
          </select>
        </label>
        <label>
          to
          <select value={to} onChange={(e) => setTo(Number(e.target.value))}>
            {LEVELS.map((l) => <option key={l} value={l}>{l.toFixed(1)}</option>)}
          </select>
        </label>
      </div>
      <ErrorBanner error={publish.error} />
      <button type="submit" className="button" disabled={publish.isPending}>Publish match</button>
    </form>
  )
}

export default function BookingPage() {
  const { id = '' } = useParams()
  const booking = useBooking(id)
  const courts = useCourts()
  const matches = useMyMatches()
  const confirm = useBookingAction('confirm')
  const cancel = useBookingAction('cancel')
  const [asking, setAsking] = useState(false)
  const left = useSecondsLeft(booking.data?.heldUntil ?? new Date(0).toISOString())

  if (booking.isPending) return <Loading what="booking" />
  if (booking.isError) return <section><ErrorBanner error={booking.error} /><Link to="/bookings">Back to my bookings</Link></section>

  const b = booking.data
  const court = courts.data?.find((c) => c.id === b.courtId)?.name ?? 'Court'
  const lapsed = b.status === 'Expired' || (b.status === 'Held' && left <= 0)
  const match = matches.data?.find((m) => m.bookingId === b.id)

  return (
    <section className="narrow">
      <h1>{court}</h1>
      <p className="lead">
        {formatDay(b.slotStart)}, {formatRange(b.slotStart, b.slotEnd)} · {formatEuro(b.priceCents)} <StatusBadge status={lapsed ? 'Expired' : b.status} />
      </p>

      {b.status === 'Held' && !lapsed && (
        <div className="card">
          <Countdown until={b.heldUntil} />
          <p className="muted">Nobody else can book this slot while it is held. Confirm to keep it (no payment is taken in this demo).</p>
          <ErrorBanner error={confirm.error} />
          <div className="row">
            <button type="button" className="button" disabled={confirm.isPending} onClick={() => confirm.mutate(b.id)}>Confirm booking</button>
            <button type="button" className="button button-ghost" disabled={cancel.isPending} onClick={() => cancel.mutate(b.id)}>Release slot</button>
          </div>
        </div>
      )}

      {lapsed && (
        <div className="card">
          <p>The 10-minute hold has run out and the slot is free again.</p>
          <ErrorBanner error={confirm.error} />
          <Link to="/" className="button">Pick another slot</Link>
        </div>
      )}

      {b.status === 'Confirmed' && (
        <>
          <div className="card">
            <p>Your court is booked. Free cancellation up to 24 hours before it starts.</p>
            <ErrorBanner error={cancel.error} />
            {asking ? (
              <div className="row">
                <span>Cancel this booking?</span>
                <button type="button" className="button button-danger" disabled={cancel.isPending} onClick={() => cancel.mutate(b.id, { onSuccess: () => setAsking(false) })}>Yes, cancel</button>
                <button type="button" className="button button-ghost" onClick={() => setAsking(false)}>Keep it</button>
              </div>
            ) : (
              <button type="button" className="button button-ghost" onClick={() => setAsking(true)}>Cancel booking</button>
            )}
          </div>
          {match ? (
            <div className="card">
              <h2>Open match</h2>
              <p>{match.playersCount} of {match.capacity} players · <StatusBadge status={match.status} /> · <Link to="/matches?tab=mine">See it on the board</Link></p>
            </div>
          ) : (
            <PublishMatchForm booking={b} />
          )}
        </>
      )}

      {b.status === 'Cancelled' && <p className="muted">This booking was cancelled. <Link to="/">Book another court</Link></p>}
    </section>
  )
}
