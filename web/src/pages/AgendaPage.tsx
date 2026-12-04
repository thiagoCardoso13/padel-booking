import { useState } from 'react'
import { useAgenda, useBookingAction } from '../api/queries'
import type { AgendaEntry } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { DayPicker } from '../components/DayPicker'
import { ErrorBanner, Loading, StatusBadge } from '../components/ui'
import { clubToday, formatEuro, formatRange } from '../lib/time'

export function AgendaRow({ entry, onCancel, busy }: { entry: AgendaEntry; onCancel: (id: string) => void; busy: boolean }) {
  const [asking, setAsking] = useState(false)
  return (
    <li className="list-row">
      <span>
        <strong>{formatRange(entry.slotStart, entry.slotEnd)}</strong> · {entry.courtName} · {entry.playerName}
      </span>
      <span className="row">
        {formatEuro(entry.priceCents)} <StatusBadge status={entry.status} />
        {asking ? (
          <>
            <button type="button" className="button button-small button-danger" disabled={busy} onClick={() => { onCancel(entry.bookingId); setAsking(false) }}>
              Confirm cancel
            </button>
            <button type="button" className="button button-small button-ghost" onClick={() => setAsking(false)}>Keep</button>
          </>
        ) : (
          <button type="button" className="button button-small button-ghost" aria-label={`Cancel ${entry.courtName} ${formatRange(entry.slotStart, entry.slotEnd)} for ${entry.playerName}`} onClick={() => setAsking(true)}>
            Cancel
          </button>
        )}
      </span>
    </li>
  )
}

export default function AgendaPage() {
  const { isOwner } = useAuth()
  const [date, setDate] = useState(clubToday())
  const agenda = useAgenda(date, isOwner)
  const cancel = useBookingAction('cancel')

  if (!isOwner) {
    return <p role="alert" className="banner banner-error">The agenda is for the club owner.</p>
  }

  return (
    <section>
      <h1>Day agenda</h1>
      <p className="muted">Everything holding a court that day. The owner can free a court at any time.</p>
      <DayPicker date={date} onChange={setDate} />
      <ErrorBanner error={cancel.error} />
      {agenda.isPending && <Loading what="the agenda" />}
      <ErrorBanner error={agenda.error} />
      {agenda.data?.entries.length === 0 && <p>Nothing booked that day.</p>}
      <ul className="list">
        {agenda.data?.entries.map((e) => (
          <AgendaRow key={e.bookingId} entry={e} busy={cancel.isPending} onCancel={(id) => cancel.mutate(id)} />
        ))}
      </ul>
    </section>
  )
}
