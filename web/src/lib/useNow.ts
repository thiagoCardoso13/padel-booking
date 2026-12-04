import { useEffect, useState } from 'react'

/** The current time in milliseconds, refreshed on an interval. */
export function useNow(tickMs = 1000): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), tickMs)
    return () => clearInterval(timer)
  }, [tickMs])
  return now
}

/** Seconds from now to a moment, ticking every second. Never below zero. */
export function useSecondsLeft(until: string): number {
  const now = useNow(1000)
  return Math.max(0, (new Date(until).getTime() - now) / 1000)
}
