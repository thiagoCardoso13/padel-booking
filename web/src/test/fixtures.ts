import type { Availability, Booking, Match } from '../api/types'

const slot = (start: string, end: string, priceCents: number, available = true) => ({ start, end, priceCents, available })

/** Wed 2027-02-17: 09:00 off-peak, 18:00 peak. Court 1 is taken at 09:00. */
export const availability: Availability = {
  date: '2027-02-17',
  courts: [
    {
      courtId: 'c1',
      courtName: 'Court 1',
      slots: [slot('2027-02-17T08:00:00Z', '2027-02-17T09:30:00Z', 2000, false), slot('2027-02-17T17:00:00Z', '2027-02-17T18:30:00Z', 3200)],
    },
    {
      courtId: 'c2',
      courtName: 'Court 2',
      slots: [slot('2027-02-17T08:00:00Z', '2027-02-17T09:30:00Z', 2000), slot('2027-02-17T17:00:00Z', '2027-02-17T18:30:00Z', 3200)],
    },
  ],
}

export const courts = [
  { id: 'c1', name: 'Court 1' },
  { id: 'c2', name: 'Court 2' },
]

export const booking = (over: Partial<Booking> = {}): Booking => ({
  id: 'b1',
  courtId: 'c1',
  playerId: 'p1',
  slotStart: '2027-02-17T17:00:00Z',
  slotEnd: '2027-02-17T18:30:00Z',
  priceCents: 3200,
  status: 'Held',
  heldUntil: new Date(Date.now() + 9 * 60_000).toISOString(),
  ...over,
})

export const match = (over: Partial<Match> = {}): Match => ({
  id: 'm1',
  bookingId: 'b9',
  courtId: 'c1',
  courtName: 'Court 1',
  slotStart: '2027-02-20T09:00:00Z',
  slotEnd: '2027-02-20T10:30:00Z',
  levelFrom: 3,
  levelTo: 5,
  status: 'Open',
  playersCount: 2,
  capacity: 4,
  pricePerPlayerCents: 800,
  joined: false,
  organizedByMe: false,
  players: [
    { name: 'Marc Soler', level: 3.5, isOrganizer: true },
    { name: 'Irene Vidal', level: 5, isOrganizer: false },
  ],
  ...over,
})
