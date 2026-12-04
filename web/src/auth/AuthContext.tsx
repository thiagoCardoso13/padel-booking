import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { onSessionLost, request, tokenStore } from '../api/client'
import type { AuthResult, Player } from '../api/types'

type Auth = {
  player: Player | null
  isOwner: boolean
  login: (email: string, password: string) => Promise<void>
  register: (input: { name: string; email: string; password: string; level: number }) => Promise<void>
  logout: () => void
}

const PLAYER_KEY = 'padel.player'
const AuthContext = createContext<Auth | null>(null)

function storedPlayer(): Player | null {
  if (!tokenStore.get()) return null
  try {
    return JSON.parse(sessionStorage.getItem(PLAYER_KEY) ?? 'null') as Player | null
  } catch {
    return null
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [player, setPlayer] = useState<Player | null>(storedPlayer)
  const queryClient = useQueryClient()

  const signOut = useCallback(() => {
    tokenStore.set(null)
    sessionStorage.removeItem(PLAYER_KEY)
    setPlayer(null)
    queryClient.clear() // nothing of the last person stays in memory
  }, [queryClient])

  // If the server says the token is no longer good, the visit is over.
  useEffect(() => onSessionLost(signOut), [signOut])

  const accept = useCallback((result: AuthResult) => {
    tokenStore.set(result.token)
    sessionStorage.setItem(PLAYER_KEY, JSON.stringify(result.player))
    setPlayer(result.player)
  }, [])

  const value = useMemo<Auth>(
    () => ({
      player,
      isOwner: player?.role === 'Owner',
      login: async (email, password) => accept(await request<AuthResult>('POST', '/auth/login', { email, password })),
      register: async (input) => accept(await request<AuthResult>('POST', '/auth/register', input)),
      logout: signOut,
    }),
    [player, accept, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): Auth {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth must be used inside AuthProvider')
  return value
}
