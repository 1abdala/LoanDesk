import { describe, expect, it } from 'vitest'
import { formatDateTimeMyt, formatDays, formatRinggit } from './format'

describe('formatDateTimeMyt (A-13)', () => {
  it('shows UTC times in Malaysia time, 8 hours ahead', () => {
    expect(formatDateTimeMyt('2026-12-07T03:15:00Z')).toBe('7 Dec 2026, 11:15 MYT')
  })

  it('moves to the next Malaysian day after 16:00 UTC', () => {
    expect(formatDateTimeMyt('2026-12-07T16:30:00Z')).toBe('8 Dec 2026, 00:30 MYT')
  })
})

describe('formatRinggit (A-01)', () => {
  it('formats amounts as ringgit with two decimals', () => {
    expect(formatRinggit(180000)).toBe('RM 180,000.00')
    expect(formatRinggit(19999.99)).toBe('RM 19,999.99')
  })

  it('shows a dash for a missing amount', () => {
    expect(formatRinggit(null)).toBe('–')
  })
})

describe('formatDays (US-13)', () => {
  it('shows one decimal', () => {
    expect(formatDays(6)).toBe('6.0 days')
    expect(formatDays(4.5)).toBe('4.5 days')
  })

  it('shows a dash rather than 0 when nothing is decided yet', () => {
    expect(formatDays(null)).toBe('–')
  })
})
