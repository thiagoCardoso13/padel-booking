import { screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { AuthProvider } from '../auth/AuthContext'
import { request } from '../api/client'
import { lucia, mockApi, signIn } from '../test/utils'
import { RequireAuth } from './ui'

function app(route: string) {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={[route]}>
        <AuthProvider>
          <Routes>
            <Route path="/login" element={<p>login page</p>} />
            <Route path="/bookings" element={<RequireAuth><p>my bookings</p></RequireAuth>} />
          </Routes>
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('RequireAuth', () => {
  it('sends a visitor to sign-in', () => {
    signIn(null)
    app('/bookings')
    expect(screen.getByText('login page')).toBeInTheDocument()
  })

  it('lets a signed-in player through', () => {
    signIn(lucia)
    app('/bookings')
    expect(screen.getByText('my bookings')).toBeInTheDocument()
  })

  it('signs the player out when the server rejects the token', async () => {
    signIn(lucia)
    mockApi({ 'GET /api/me/bookings': { status: 401, json: undefined } })
    app('/bookings')
    expect(screen.getByText('my bookings')).toBeInTheDocument()

    await expect(request('GET', '/me/bookings')).rejects.toThrow()

    await waitFor(() => expect(screen.getByText('login page')).toBeInTheDocument())
    expect(sessionStorage.getItem('padel.token')).toBeNull()
  })
})
