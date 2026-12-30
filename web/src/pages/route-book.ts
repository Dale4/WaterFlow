import type { RouteWalk } from '../api/readings.ts'
import type { ReadingWarning } from './reading-check.ts'

export type RouteCapture = {
  id?: number
  tenantId: string
  route: string
  serviceLocationId: number
  readDate: string
  registerValue: number
  readType: 'regular' | 'estimated' | 'no_access' | 'meter_broken'
  readerNote: string | null
  createdAt: string
  status: string
  warnings: ReadingWarning[]
  disposition: 'pending' | 'exists'
}

export type StoredBook = {
  key: string
  tenantId: string
  savedAt: string
  walk: RouteWalk
}

export function pacificToday(now = new Date()) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'America/Los_Angeles',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(now)
  const year = parts.find((part) => part.type === 'year')?.value
  const month = parts.find((part) => part.type === 'month')?.value
  const day = parts.find((part) => part.type === 'day')?.value
  if (!year || !month || !day) {
    return ''
  }
  return `${year}-${month}-${day}`
}

export function bookKey(tenantId: string, readDate: string, route: string) {
  return `${tenantId}\u001f${readDate}\u001f${route}`
}

export function ownedBooks(books: StoredBook[], tenantId: string | null) {
  if (tenantId !== null) {
    return books.filter((book) => book.tenantId === tenantId)
  }
  if (books.length === 0) {
    return books
  }
  const latest = books.reduce((best, book) => (book.savedAt > best.savedAt ? book : best))
  return books.filter((book) => book.tenantId === latest.tenantId)
}

export function chooseBook(
  books: StoredBook[],
  tenantId: string | null,
  route: string | undefined,
  today: string,
) {
  const owned = ownedBooks(books, tenantId)
  const onRoute = route === undefined ? owned : owned.filter((book) => book.walk.route === route)
  if (onRoute.length === 0) {
    return null
  }
  const todayBooks = onRoute.filter((book) => book.walk.readDate === today)
  const pool = todayBooks.length > 0 ? todayBooks : onRoute
  return pool.reduce((best, book) => (book.savedAt > best.savedAt ? book : best))
}

export function routeNamesFrom(books: StoredBook[], tenantId: string | null) {
  const owned = ownedBooks(books, tenantId)
  const names: string[] = []
  const newest = owned.reduce<StoredBook | null>((best, book) => {
    if (!best || book.savedAt > best.savedAt) {
      return book
    }
    return best
  }, null)
  const ordered = newest ? [newest, ...owned.filter((book) => book !== newest)] : owned
  for (const book of ordered) {
    for (const name of book.walk.routes) {
      if (!names.includes(name)) {
        names.push(name)
      }
    }
  }
  return names
}

export function captureFor(captures: RouteCapture[], locationId: number, readDate: string) {
  return captures.find((item) => item.serviceLocationId === locationId && item.readDate === readDate)
}

export function queueText(count: number) {
  if (count === 1) {
    return '1 reading saved on this phone.'
  }
  if (count > 1) {
    return `${count} readings saved on this phone.`
  }
  return null
}
