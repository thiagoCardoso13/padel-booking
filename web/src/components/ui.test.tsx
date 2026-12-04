import { act, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Countdown, Seats } from './ui'

describe('Countdown', () => {
  beforeEach(() => vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] }))
  afterEach(() => vi.useRealTimers())

  it('counts down every second and turns urgent in the last minute', () => {
    vi.setSystemTime(new Date('2027-02-10T12:00:00Z'))
    render(<Countdown until="2027-02-10T12:10:00Z" />)
    expect(screen.getByRole('timer')).toHaveTextContent('10:00')
    expect(screen.getByRole('timer')).not.toHaveClass('countdown-urgent')

    act(() => vi.advanceTimersByTime(9 * 60_000 + 30_000))
    expect(screen.getByRole('timer')).toHaveTextContent('0:30')
    expect(screen.getByRole('timer')).toHaveClass('countdown-urgent')
  })

  it('says the hold has run out at zero and stays there', () => {
    vi.setSystemTime(new Date('2027-02-10T12:00:00Z'))
    render(<Countdown until="2027-02-10T12:00:03Z" />)

    act(() => vi.advanceTimersByTime(5000))

    expect(screen.getByRole('timer')).toHaveTextContent('The hold has run out')
  })
})

describe('Seats', () => {
  it('describes how many of the four seats are taken', () => {
    render(<Seats taken={3} total={4} />)
    expect(screen.getByRole('img', { name: '3 of 4 players' })).toBeInTheDocument()
  })
})
