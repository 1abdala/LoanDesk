// Display formats. The API sends UTC times and plain numbers; the bank works in
// Malaysia time and ringgit (A-01, A-13).

const MALAYSIA_TIME_ZONE = 'Asia/Kuala_Lumpur'

const dateTimeFormat = new Intl.DateTimeFormat('en-MY', {
  timeZone: MALAYSIA_TIME_ZONE,
  day: 'numeric', month: 'short', year: 'numeric',
  hour: '2-digit', minute: '2-digit', hour12: false,
})

const dateFormat = new Intl.DateTimeFormat('en-MY', {
  timeZone: MALAYSIA_TIME_ZONE, day: 'numeric', month: 'short', year: 'numeric',
})

const ringgitFormat = new Intl.NumberFormat('en-MY', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** "2026-12-07T03:15:00Z" -> "7 Dec 2026, 11:15 MYT". */
export function formatDateTimeMyt(utc: string): string {
  return `${dateTimeFormat.format(new Date(utc))} MYT`
}

/** Date part only, in Malaysia time. */
export function formatDateMyt(utc: string): string {
  return dateFormat.format(new Date(utc))
}

/** 180000 -> "RM 180,000.00". Missing values show as an en dash. */
export function formatRinggit(amount: number | null | undefined): string {
  return amount == null ? '–' : `RM ${ringgitFormat.format(amount)}`
}

/** Dashboard averages: one decimal, or an en dash when nothing is decided yet (US-13 #3). */
export function formatDays(days: number | null | undefined): string {
  return days == null ? '–' : `${days.toFixed(1)} days`
}

/** 1048576 -> "1.0 MB", 204800 -> "200 KB". */
export function formatFileSize(bytes: number): string {
  if (bytes >= 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
  return `${Math.max(1, Math.round(bytes / 1024))} KB`
}
