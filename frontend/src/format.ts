// Numbers use the separators of the browser's language (1,234.50 or 1.234,50). Month names are in Spanish.
const amountFormat = new Intl.NumberFormat(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const wholeAmountFormat = new Intl.NumberFormat(undefined, { maximumFractionDigits: 0 })
const shortAmountFormat = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 })
const dateFormat = new Intl.DateTimeFormat('es', { day: 'numeric', month: 'short', year: 'numeric' })
const dayMonthFormat = new Intl.DateTimeFormat('es', { day: 'numeric', month: 'short' })

const withSign = (amount: number, digits: string) => `${amount < 0 ? '−' : ''}$${digits}`

// -1234.5 becomes "−$1,234.50".
export const money = (amount: number) => withSign(amount, amountFormat.format(Math.abs(amount)))

// Shorter form for the chart: no cents, and "$12 mil" or "$1.5 M" when the number is large.
export function axisMoney(amount: number) {
  const size = Math.abs(amount)
  if (size >= 1_000_000) return withSign(amount, `${shortAmountFormat.format(size / 1_000_000)} M`)
  if (size >= 10_000) return withSign(amount, `${shortAmountFormat.format(size / 1000)} mil`)
  return withSign(amount, wholeAmountFormat.format(size))
}

// The API sends dates as "2027-01-31". Building the Date from its parts keeps it in the local time zone;
// new Date("2027-01-31") would mean midnight UTC, which is still the day before in the Americas.
function parseDate(isoDate: string) {
  const [year, month, day] = isoDate.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export const formatDate = (isoDate: string) => dateFormat.format(parseDate(isoDate))

export const formatDayMonth = (isoDate: string) => dayMonthFormat.format(parseDate(isoDate))

// Today in the user's time zone, in the format the API expects.
export function todayIso() {
  const now = new Date()
  const twoDigits = (value: number) => String(value).padStart(2, '0')
  return `${now.getFullYear()}-${twoDigits(now.getMonth() + 1)}-${twoDigits(now.getDate())}`
}

// Text of a number input as the API wants it: a number, or null when the box is empty.
export const numberOrNull = (text: string) => (text.trim() === '' ? null : Number(text))
