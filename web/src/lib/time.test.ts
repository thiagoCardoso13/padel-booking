import { describe, expect, it } from 'vitest'
import { addDays, clubToday, formatCountdown, formatDay, formatEuro, formatRange, formatTime } from './time'

describe('club time', () => {
  it('shows the club date, which is already tomorrow late in the evening UTC', () => {
    expect(clubToday(new Date('2027-02-10T22:30:00Z'))).toBe('2027-02-10') // 23:30 in Madrid
    expect(clubToday(new Date('2027-02-10T23:30:00Z'))).toBe('2027-02-11') // 00:30 in Madrid
  })

  it('follows summer time too', () => {
    expect(clubToday(new Date('2027-06-15T21:59:00Z'))).toBe('2027-06-15') // 23:59 (UTC+2)
    expect(clubToday(new Date('2027-06-15T22:00:00Z'))).toBe('2027-06-16')
  })

  it('formats times in Madrid whatever the computer zone is, across the spring change', () => {
    expect(formatTime('2027-03-28T00:30:00Z')).toBe('01:30') // still winter time
    expect(formatTime('2027-03-28T01:30:00Z')).toBe('03:30') // 02:30 does not exist
    expect(formatRange('2027-02-17T08:00:00Z', '2027-02-17T09:30:00Z')).toBe('09:00–10:30')
  })

  it('adds days on calendar dates, over month ends and the clock change', () => {
    expect(addDays('2027-02-27', 2)).toBe('2027-03-01')
    expect(addDays('2027-03-27', 1)).toBe('2027-03-28')
    expect(addDays('2027-03-28', 1)).toBe('2027-03-29')
    expect(addDays('2027-01-01', -1)).toBe('2026-12-31')
  })

  it('names days and prices the way the club writes them', () => {
    expect(formatDay('2027-02-17')).toBe('Wed 17 Feb')
    expect(formatDay('2027-02-17T08:00:00Z')).toBe('Wed 17 Feb')
    expect(formatEuro(3200)).toBe('€32.00')
    expect(formatEuro(500)).toBe('€5.00')
  })

  it('counts down in minutes and seconds and never goes negative', () => {
    expect(formatCountdown(600)).toBe('10:00')
    expect(formatCountdown(59.2)).toBe('1:00')
    expect(formatCountdown(61)).toBe('1:01')
    expect(formatCountdown(-5)).toBe('0:00')
  })
})
