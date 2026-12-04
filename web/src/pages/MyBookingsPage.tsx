import { Link } from 'react-router-dom'
import { useCourts, useMyBookings } from '../api/queries'
import type { Booking } from '../api/types'
import { ErrorBanner, Loading, StatusBadge } from '../components/ui'
import { formatDay, formatEuro, formatRange } from '../lib/time'
import { useNow } from '../lib/useNow'

export default function MyBookingsPage() {
  const bookings = useMyBookings()
  const courts = useCourts()
  const now = useNow(30_000)
  const name = (id: string) => courts.data?.find((c) => c.id === id)?.name ?? 'Court'

  if (bookings.isPending) return <Loading what="your bookings" />
  if (bookings.isError) return <ErrorBanner error={bookings.error} />

  const live = (b: Booking) =>
    (b.status === 'Confirmed' || (b.status === 'Held' && new Date(b.heldUntil).getTime() > now)) && new Date(b.slotEnd).getTime() > now
  const upcoming = bookings.data.filter(live).reverse() // server sends newest first; soonest first reads better
  const rest = bookings.data.filter((b) => !live(b))

  const row = (b: Booking) => (
    <li key={b.id}>
      <Link to={`/bookings/${b.id}`} className="list-row">
        <span>
          <strong>{name(b.courtId)}</strong> · {formatDay(b.slotStart)}, {formatRange(b.slotStart, b.slotEnd)}
        </span>
        <span>{formatEuro(b.priceCents)} <StatusBadge status={b.status === 'Held' && !live(b) ? 'Expired' : b.status} /></span>
      </Link>
    </li>
  )

  return (
    <section>
      <h1>My bookings</h1>
      {bookings.data.length === 0 && <p>No bookings yet. <Link to="/">Book a court</Link></p>}
      {upcoming.length > 0 && (
        <>
          <h2>Upcoming</h2>
          <ul className="list">{upcoming.map(row)}</ul>
        </>
      )}
      {rest.length > 0 && (
        <>
          <h2>Past and cancelled</h2>
          <ul className="list">{rest.map(row)}</ul>
        </>
      )}
    </section>
  )
}
