import { addDays, formatDay } from '../lib/time'

type Props = { date: string; min?: string; max?: string; onChange: (date: string) => void }

export function DayPicker({ date, min, max, onChange }: Props) {
  return (
    <div className="daypicker">
      <button type="button" aria-label="Previous day" disabled={min !== undefined && date <= min} onClick={() => onChange(addDays(date, -1))}>
        ‹
      </button>
      <label>
        <span className="sr-only">Day</span>
        <input type="date" value={date} min={min} max={max} onChange={(e) => e.target.value && onChange(e.target.value)} />
      </label>
      <strong aria-live="polite">{formatDay(date)}</strong>
      <button type="button" aria-label="Next day" disabled={max !== undefined && date >= max} onClick={() => onChange(addDays(date, 1))}>
        ›
      </button>
    </div>
  )
}
