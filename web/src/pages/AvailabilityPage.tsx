import { useNavigate, useSearchParams } from 'react-router-dom'
import { useAvailability, useHold } from '../api/queries'
import type { Availability, CourtAvailability, SlotInfo } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { DayPicker } from '../components/DayPicker'
import { ErrorBanner, Loading } from '../components/ui'
import { useNow } from '../lib/useNow'
import { addDays, BOOKING_WINDOW_DAYS, clubToday, formatEuro, formatRange, formatTime } from '../lib/time'

type SlotGridProps = {
  availability: Availability
  now: number
  onPick: (court: CourtAvailability, slot: SlotInfo) => void
  busy?: boolean
}

/** Rows are times, columns are courts. A free cell is a button; taken and past cells are not. */
export function SlotGrid({ availability, now, onPick, busy }: SlotGridProps) {
  const { courts } = availability
  if (courts.length === 0 || courts[0].slots.length === 0) {
    return <p className="muted">The club is closed that day.</p>
  }
  const base = Math.min(...courts.flatMap((c) => c.slots.map((s) => s.priceCents)))
  return (
    <div className="grid-scroll">
      <table className="slot-grid">
        <thead>
          <tr>
            <th scope="col">Time</th>
            {courts.map((c) => (
              <th key={c.courtId} scope="col">{c.courtName}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {courts[0].slots.map((row, i) => (
            <tr key={row.start}>
              <th scope="row">{formatRange(row.start, row.end)}</th>
              {courts.map((court) => {
                const slot = court.slots[i]
                const past = new Date(slot.start).getTime() <= now
                if (slot.available) {
                  return (
                    <td key={court.courtId}>
                      <button
                        type="button"
                        className={`cell cell-free ${slot.priceCents > base ? 'cell-peak' : ''}`}
                        disabled={busy}
                        aria-label={`${court.courtName}, ${formatTime(slot.start)} to ${formatTime(slot.end)}, ${formatEuro(slot.priceCents)}`}
                        onClick={() => onPick(court, slot)}
                      >
                        {formatEuro(slot.priceCents)}
                      </button>
                    </td>
                  )
                }
                return (
                  <td key={court.courtId}>
                    <span className="cell cell-taken">{past ? 'Past' : 'Taken'}</span>
                  </td>
                )
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

export default function AvailabilityPage() {
  const today = clubToday()
  const max = addDays(today, BOOKING_WINDOW_DAYS)
  const [params, setParams] = useSearchParams()
  const requested = params.get('date') ?? today
  const date = requested < today ? today : requested > max ? max : requested
  const { player } = useAuth()
  const navigate = useNavigate()
  const { data, error, isPending } = useAvailability(date)
  const hold = useHold()
  const now = useNow(30_000)

  const pick = (court: CourtAvailability, slot: SlotInfo) => {
    if (!player) {
      navigate('/login', { state: { from: `/?date=${date}` } })
      return
    }
    hold.mutate({ courtId: court.courtId, slotStart: slot.start }, { onSuccess: (booking) => navigate(`/bookings/${booking.id}`) })
  }

  return (
    <section>
      <h1>Book a court</h1>
      <p className="muted">Pick a free slot. It is held for you for 10 minutes while you confirm.</p>
      <DayPicker date={date} min={today} max={max} onChange={(d) => setParams({ date: d })} />
      <ErrorBanner error={hold.error} />
      {isPending && <Loading what="courts" />}
      <ErrorBanner error={error} />
      {data && <SlotGrid availability={data} now={now} onPick={pick} busy={hold.isPending} />}
      {!player && <p className="muted">You will be asked to sign in when you pick a slot.</p>}
    </section>
  )
}
