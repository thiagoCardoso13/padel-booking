export type Court = { id: string; name: string }

export type SlotInfo = { start: string; end: string; priceCents: number; available: boolean }
export type CourtAvailability = { courtId: string; courtName: string; slots: SlotInfo[] }
export type Availability = { date: string; courts: CourtAvailability[] }

export type Role = 'Player' | 'Owner'
export type Player = { id: string; name: string; email: string; level: number; role: Role }
export type AuthResult = { token: string; expiresAt: string; player: Player }

export type BookingStatus = 'Held' | 'Confirmed' | 'Cancelled' | 'Expired'
export type Booking = {
  id: string
  courtId: string
  playerId: string
  slotStart: string
  slotEnd: string
  priceCents: number
  status: BookingStatus
  heldUntil: string
}

export type MatchStatus = 'Open' | 'Full' | 'Released' | 'Cancelled'
export type MatchPlayer = { name: string; level: number; isOrganizer: boolean }
export type Match = {
  id: string
  bookingId: string
  courtId: string
  courtName: string
  slotStart: string
  slotEnd: string
  levelFrom: number
  levelTo: number
  status: MatchStatus
  playersCount: number
  capacity: number
  pricePerPlayerCents: number
  joined: boolean
  organizedByMe: boolean
  players: MatchPlayer[]
}

export type AgendaEntry = {
  bookingId: string
  courtId: string
  courtName: string
  playerName: string
  slotStart: string
  slotEnd: string
  priceCents: number
  status: BookingStatus
}
export type Agenda = { date: string; entries: AgendaEntry[] }
