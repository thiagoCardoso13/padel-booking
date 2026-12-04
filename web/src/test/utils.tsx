import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { vi } from 'vitest'
import { AuthProvider } from '../auth/AuthContext'
import type { Player } from '../api/types'

export const lucia: Player = { id: 'p1', name: 'Lucia Ferrer', email: 'lucia@example.com', level: 4, role: 'Player' }
export const owner: Player = { id: 'p9', name: 'Club Owner', email: 'owner@example.com', level: 4, role: 'Owner' }

/** Pretends someone signed in earlier in this tab. */
export function signIn(player: Player | null) {
  sessionStorage.clear()
  if (!player) return
  sessionStorage.setItem('padel.token', 'test-token')
  sessionStorage.setItem('padel.player', JSON.stringify(player))
}

type Handler = (request: { body: unknown; url: string }) => { status?: number; json?: unknown }
export type Routes = Record<string, Handler | { status?: number; json?: unknown }>

/** Replaces fetch. Keys look like "GET /api/courts" (query string ignored unless the key has one). */
export function mockApi(routes: Routes) {
  const calls: { key: string; body: unknown; headers: Record<string, string> }[] = []
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input)
    const method = init?.method ?? 'GET'
    const [path] = url.split('?')
    const key = routes[`${method} ${url}`] ? `${method} ${url}` : `${method} ${path}`
    const body = init?.body ? JSON.parse(String(init.body)) : undefined
    calls.push({ key, body, headers: (init?.headers ?? {}) as Record<string, string> })
    const route = routes[key]
    if (!route) return new Response(JSON.stringify({ title: 'Not mocked', detail: `No mock for ${key}` }), { status: 599 })
    const result = typeof route === 'function' ? route({ body, url }) : route
    return new Response(result.json === undefined ? null : JSON.stringify(result.json), {
      status: result.status ?? 200,
      headers: { 'Content-Type': 'application/json' },
    })
  })
  vi.stubGlobal('fetch', fetchMock)
  return { calls, fetchMock, count: (key: string) => calls.filter((c) => c.key === key).length }
}

// Test helper file, not part of the app bundle: fast refresh does not apply.
// oxlint-disable-next-line react/only-export-components
function Where() {
  const location = useLocation()
  return <output data-testid="where">{location.pathname + location.search}</output>
}

/** Renders inside the same providers as the real app, at a given address. */
export function renderApp(ui: ReactElement, { route = '/', path = '*' }: { route?: string; path?: string } = {}) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 0 }, mutations: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[route]}>
        <AuthProvider>
          <Routes>
            <Route path={path} element={ui} />
            <Route path="*" element={<p>elsewhere</p>} />
          </Routes>
          <Where />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}
