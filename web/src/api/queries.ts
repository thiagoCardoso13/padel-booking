import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { request } from './client'
import type { Agenda, Availability, Booking, Court, Match } from './types'

export const keys = {
  courts: ['courts'] as const,
  availability: (date: string) => ['availability', date] as const,
  bookings: ['bookings'] as const,
  booking: (id: string) => ['booking', id] as const,
  matches: (level: number | null) => ['matches', 'open', level] as const,
  myMatches: ['matches', 'mine'] as const,
  agenda: (date: string) => ['agenda', date] as const,
}

export const useCourts = () =>
  useQuery({ queryKey: keys.courts, queryFn: () => request<Court[]>('GET', '/courts'), staleTime: 5 * 60_000 })

export const useAvailability = (date: string) =>
  useQuery({
    queryKey: keys.availability(date),
    queryFn: () => request<Availability>('GET', `/availability?date=${date}`),
    refetchInterval: 30_000,
  })

export const useMyBookings = () =>
  useQuery({ queryKey: keys.bookings, queryFn: () => request<Booking[]>('GET', '/me/bookings') })

export const useBooking = (id: string) =>
  useQuery({ queryKey: keys.booking(id), queryFn: () => request<Booking>('GET', `/bookings/${id}`) })

export const useOpenMatches = (level: number | null) =>
  useQuery({
    queryKey: keys.matches(level),
    queryFn: () => request<Match[]>('GET', level === null ? '/matches' : `/matches?level=${level}`),
  })

export const useMyMatches = () =>
  useQuery({ queryKey: keys.myMatches, queryFn: () => request<Match[]>('GET', '/me/matches') })

export const useAgenda = (date: string, enabled: boolean) =>
  useQuery({
    queryKey: keys.agenda(date),
    queryFn: () => request<Agenda>('GET', `/owner/agenda?date=${date}`),
    enabled,
  })

/** After any change to bookings or matches, everything that shows them is read again. */
function useRefreshAll() {
  const client = useQueryClient()
  return () =>
    Promise.all(
      ['availability', 'bookings', 'booking', 'matches', 'agenda'].map((k) => client.invalidateQueries({ queryKey: [k] })),
    )
}

export function useHold() {
  const refresh = useRefreshAll()
  return useMutation({
    mutationFn: (input: { courtId: string; slotStart: string }) => request<Booking>('POST', '/bookings', input),
    onSettled: refresh,
  })
}

export function useBookingAction(action: 'confirm' | 'cancel') {
  const refresh = useRefreshAll()
  return useMutation({
    mutationFn: (id: string) => request<Booking>('POST', `/bookings/${id}/${action}`),
    onSettled: refresh,
  })
}

export function usePublishMatch() {
  const refresh = useRefreshAll()
  return useMutation({
    mutationFn: (input: { bookingId: string; levelFrom: number; levelTo: number }) =>
      request<Match>('POST', `/bookings/${input.bookingId}/match`, { levelFrom: input.levelFrom, levelTo: input.levelTo }),
    onSettled: refresh,
  })
}

export function useMatchAction(action: 'join' | 'leave' | 'cancel') {
  const refresh = useRefreshAll()
  return useMutation({
    mutationFn: (id: string) => request<Match>('POST', `/matches/${id}/${action}`),
    onSettled: refresh,
  })
}
