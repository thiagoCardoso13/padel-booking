import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { formatCountdown } from '../lib/time'
import { useSecondsLeft } from '../lib/useNow'

export function ErrorBanner({ error }: { error: unknown }) {
  if (!error) return null
  const message = error instanceof ApiError ? error.message : 'Something went wrong. Try again.'
  return (
    <p role="alert" className="banner banner-error">
      {message}
    </p>
  )
}

export function Loading({ what }: { what: string }) {
  return (
    <p role="status" className="muted">
      Loading {what}…
    </p>
  )
}

export function StatusBadge({ status }: { status: string }) {
  return <span className={`badge badge-${status.toLowerCase()}`}>{status}</span>
}

/** Sends visitors who are not signed in to the sign-in page, and brings them back after. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { player } = useAuth()
  const location = useLocation()
  if (!player) return <Navigate to="/login" state={{ from: location.pathname + location.search }} replace />
  return children
}

/** The 10-minute hold, counting down. Says so when it has run out. */
export function Countdown({ until }: { until: string }) {
  const left = useSecondsLeft(until)
  const expired = left <= 0
  return (
    <p className={`countdown ${left < 60 ? 'countdown-urgent' : ''}`} role="timer" aria-live="off">
      {expired ? 'The hold has run out' : <>Held for you: <strong>{formatCountdown(left)}</strong></>}
    </p>
  )
}

/** Seats of a match as dots: filled for players, empty for free seats. */
export function Seats({ taken, total }: { taken: number; total: number }) {
  return (
    <span className="seats" role="img" aria-label={`${taken} of ${total} players`}>
      {Array.from({ length: total }, (_, i) => (
        <span key={i} className={i < taken ? 'seat seat-taken' : 'seat'} />
      ))}
    </span>
  )
}
