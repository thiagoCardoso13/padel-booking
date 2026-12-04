import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useMatchAction, useMyMatches, useOpenMatches } from '../api/queries'
import type { Match } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { ErrorBanner, Loading, Seats, StatusBadge } from '../components/ui'
import { formatDay, formatEuro, formatRange } from '../lib/time'

type CardProps = { match: Match; onAction: (action: 'join' | 'leave' | 'cancel', id: string) => void; busy: boolean }

export function MatchCard({ match, onAction, busy }: CardProps) {
  const live = match.status === 'Open' || match.status === 'Full'
  return (
    <li className="card match">
      <div className="match-head">
        <strong>{formatDay(match.slotStart)}, {formatRange(match.slotStart, match.slotEnd)}</strong>
        <StatusBadge status={match.status} />
      </div>
      <p className="muted">
        {match.courtName} · level {match.levelFrom.toFixed(1)}–{match.levelTo.toFixed(1)} · {formatEuro(match.pricePerPlayerCents)} each
      </p>
      <div className="match-players">
        <Seats taken={match.playersCount} total={match.capacity} />
        <span>{match.players.map((p) => p.name).join(', ')}</span>
      </div>
      <div className="row">
        {match.status === 'Open' && !match.joined && (
          <button type="button" className="button button-small" disabled={busy} onClick={() => onAction('join', match.id)}>
            Join match
          </button>
        )}
        {live && match.joined && !match.organizedByMe && (
          <button type="button" className="button button-small button-ghost" disabled={busy} onClick={() => onAction('leave', match.id)}>
            Leave
          </button>
        )}
        {live && match.organizedByMe && (
          <button type="button" className="button button-small button-ghost" disabled={busy} onClick={() => onAction('cancel', match.id)}>
            Withdraw match
          </button>
        )}
        {match.joined && live && <span className="muted">{match.organizedByMe ? 'You organize this match' : 'You are in'}</span>}
      </div>
    </li>
  )
}

export default function MatchesPage() {
  const { player } = useAuth()
  const [params, setParams] = useSearchParams()
  const tab = params.get('tab') === 'mine' ? 'mine' : 'open'
  const [fitMe, setFitMe] = useState(true)
  const open = useOpenMatches(fitMe && player ? player.level : null)
  const mine = useMyMatches()
  const join = useMatchAction('join')
  const leave = useMatchAction('leave')
  const cancel = useMatchAction('cancel')
  const active = tab === 'open' ? open : mine
  const error = join.error ?? leave.error ?? cancel.error
  const busy = join.isPending || leave.isPending || cancel.isPending

  const act = (action: 'join' | 'leave' | 'cancel', id: string) => ({ join, leave, cancel })[action].mutate(id)

  return (
    <section>
      <h1>Open matches</h1>
      <p className="muted">Short of players? Join a match someone else has booked and split the court.</p>
      <div className="tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'open'} onClick={() => setParams({})}>Open</button>
        <button type="button" role="tab" aria-selected={tab === 'mine'} disabled={!player} onClick={() => setParams({ tab: 'mine' })}>My matches</button>
      </div>
      {tab === 'open' && player && (
        <label className="check">
          <input type="checkbox" checked={fitMe} onChange={(e) => setFitMe(e.target.checked)} />
          Only matches that accept my level ({player.level.toFixed(1)})
        </label>
      )}
      <ErrorBanner error={error} />
      {active.isPending && <Loading what="matches" />}
      <ErrorBanner error={active.error} />
      {active.data?.length === 0 && <p>{tab === 'open' ? 'No open matches right now. Book a court and publish one.' : 'You are not in any match yet.'}</p>}
      <ul className="cards">
        {active.data?.map((m) => <MatchCard key={m.id} match={m} onAction={act} busy={busy} />)}
      </ul>
    </section>
  )
}
