/** The club is in Spain: every time on screen is club time, whatever the visitor's computer says. */
export const CLUB_TZ = 'Europe/Madrid'

/** How many days ahead courts can be booked (the server enforces the same window). */
export const BOOKING_WINDOW_DAYS = 28

const partsOf = (iso: Date, options: Intl.DateTimeFormatOptions) =>
  new Intl.DateTimeFormat('en-GB', { timeZone: CLUB_TZ, ...options }).format(iso)

/** Today's date in the club, as yyyy-mm-dd. */
export function clubToday(now: Date = new Date()): string {
  const [d, m, y] = partsOf(now, { day: '2-digit', month: '2-digit', year: 'numeric' }).split('/')
  return `${y}-${m}-${d}`
}

/** Calendar math on yyyy-mm-dd strings, free of time zones and daylight saving. */
export function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number)
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10)
}

export const formatTime = (iso: string) => partsOf(new Date(iso), { hour: '2-digit', minute: '2-digit', hour12: false })

export const formatRange = (start: string, end: string) => `${formatTime(start)}–${formatTime(end)}`

/** "Wed 17 Feb" for a yyyy-mm-dd date or an ISO instant. */
export function formatDay(value: string): string {
  const date = value.length === 10 ? new Date(`${value}T12:00:00Z`) : new Date(value)
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: value.length === 10 ? 'UTC' : CLUB_TZ,
    weekday: 'short',
    day: 'numeric',
    month: 'short',
  }).format(date)
}

export const formatEuro = (cents: number) =>
  new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'EUR' }).format(cents / 100)

/** Club date (yyyy-mm-dd) of an ISO instant. */
export const clubDateOf = (iso: string) => clubToday(new Date(iso))

export function formatCountdown(totalSeconds: number): string {
  const s = Math.max(0, Math.ceil(totalSeconds))
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`
}
