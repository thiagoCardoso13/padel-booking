import { useEffect, useState } from 'react'
import { getHealth } from './api'

type State = 'checking' | 'ok' | 'down'

export default function App({ check = getHealth }: { check?: typeof getHealth }) {
  const [state, setState] = useState<State>('checking')

  useEffect(() => {
    check()
      .then((h) => setState(h.status === 'ok' ? 'ok' : 'down'))
      .catch(() => setState('down'))
  }, [check])

  return (
    <main>
      <h1>Padel Booking</h1>
      <p>Court booking and open matches. Work in progress.</p>
      <p role="status">
        API: {state === 'checking' ? 'checking…' : state === 'ok' ? 'online' : 'unreachable'}
      </p>
    </main>
  )
}
