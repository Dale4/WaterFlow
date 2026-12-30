import { ApiError } from '../api/client.ts'
import {
  createReading,
  getRouteWalk,
  readingErrorMessage,
  type ReadingCreated,
  type RouteWalk,
} from '../api/readings.ts'
import { assessReading } from './reading-check.ts'
import {
  bookKey,
  chooseBook,
  ownedBooks,
  pacificToday,
  routeNamesFrom,
  type RouteCapture,
  type StoredBook,
} from './route-book.ts'

const dbName = 'waterflow-route'
const dbVersion = 1
const routePreferenceKey = 'waterflow.route-book.route'

export type RouteBookView = {
  walk: RouteWalk | null
  captures: RouteCapture[]
  offline: boolean
  error: string | null
  note: string | null
  routeNames: string[]
  ownerId: string | null
  created: ReadingCreated[]
}

type LoadInput = {
  token: string
  tenantId: string | null
  route: string | undefined
}

type KeepInput = {
  tenantId: string
  route: string
  readDate: string
  serviceLocationId: number
  registerValue: number
  readType: 'regular' | 'estimated' | 'no_access' | 'meter_broken'
  readerNote: string | null
  lastRegister: number | null
  registerDigits: number | null
  recentHigh: number | null
}

let opening: Promise<IDBDatabase> | null = null
let chain: Promise<unknown> = Promise.resolve()

function enqueue<T>(work: () => Promise<T>) {
  const run = chain.then(work, work)
  chain = run.then(
    () => undefined,
    () => undefined,
  )
  return run
}

export function rememberedRoute(): string | undefined {
  const raw = localStorage.getItem(routePreferenceKey)
  if (raw === null) {
    return undefined
  }
  try {
    const parsed = JSON.parse(raw) as { route?: unknown }
    return typeof parsed.route === 'string' ? parsed.route : undefined
  } catch {
    return undefined
  }
}

export function rememberRoute(route: string) {
  localStorage.setItem(routePreferenceKey, JSON.stringify({ route }))
}

export function loadRouteBookQueued(input: LoadInput) {
  return enqueue(() => loadRouteBook(input))
}

export function keepReadingQueued(input: KeepInput) {
  return enqueue(() => keepReading(input))
}

export function syncRouteBookQueued(token: string, tenantId: string) {
  return enqueue(() => sendPending(token, tenantId))
}

async function loadRouteBook(input: LoadInput): Promise<RouteBookView> {
  if (input.token && input.tenantId) {
    let note: string | null = null
    try {
      const report = await sendPending(input.token, input.tenantId)
      note = report.note
      const walk = await getRouteWalk(input.token, input.route)
      await putBook(input.tenantId, walk)
      void storeSiblingRoutes(input.token, input.tenantId, walk)
      await releaseEntered(input.tenantId, walk)
      const captures = await listCaptures(input.tenantId)
      rememberRoute(walk.route)
      return {
        walk,
        captures,
        offline: false,
        error: null,
        note,
        routeNames: walk.routes,
        ownerId: input.tenantId,
        created: report.created,
      }
    } catch (caught) {
      const stored = await loadStored(input.tenantId, input.route, note)
      if (isNetworkError(caught)) {
        return stored
      }
      if (stored.walk) {
        return { ...stored, offline: false, error: null, note: note ?? readingErrorMessage(caught) }
      }
      return { ...stored, offline: false, error: readingErrorMessage(caught), note }
    }
  }

  return loadStored(input.tenantId, input.route, null)
}

async function loadStored(tenantId: string | null, route: string | undefined, note: string | null): Promise<RouteBookView> {
  const books = await listBooks()
  const names = routeNamesFrom(books, tenantId)
  const chosen = chooseBook(books, tenantId, route, pacificToday())
  if (!chosen) {
    const ownerId = ownedBooks(books, tenantId)[0]?.tenantId ?? null
    return {
      walk: null,
      captures: ownerId ? await listCaptures(ownerId) : [],
      offline: true,
      error:
        names.length > 0
          ? 'This route is not on this phone yet. Connect once to download it.'
          : 'Sign in and open the route while you have a connection. It stays on this phone after that.',
      note,
      routeNames: names,
      ownerId,
      created: [],
    }
  }

  rememberRoute(chosen.walk.route)
  return {
    walk: chosen.walk,
    captures: await listCaptures(chosen.tenantId),
    offline: true,
    error: null,
    note,
    routeNames: names.length > 0 ? names : chosen.walk.routes,
    ownerId: chosen.tenantId,
    created: [],
  }
}

async function keepReading(input: KeepInput) {
  const existing = (await listCaptures(input.tenantId)).find(
    (item) => item.serviceLocationId === input.serviceLocationId && item.readDate === input.readDate,
  )
  if (existing) {
    return existing
  }

  const skipAssess = input.readType === 'no_access' || input.readType === 'meter_broken'
  const assessment = skipAssess
    ? { warnings: [] as ReturnType<typeof assessReading>['warnings'] }
    : assessReading(input.registerValue, input.lastRegister, input.registerDigits, input.recentHigh)
  const record: RouteCapture = {
    tenantId: input.tenantId,
    route: input.route,
    serviceLocationId: input.serviceLocationId,
    readDate: input.readDate,
    registerValue: input.registerValue,
    readType: input.readType,
    readerNote: input.readerNote,
    createdAt: new Date().toISOString(),
    status: skipAssess ? input.readType : assessment.warnings.length > 0 ? 'suspect' : 'valid',
    warnings: assessment.warnings,
    disposition: 'pending',
  }
  const id = await addCapture(record)
  return { ...record, id }
}

async function sendPending(token: string, tenantId: string) {
  const pending = (await listCaptures(tenantId))
    .filter((item) => item.disposition === 'pending' && item.id !== undefined)
    .sort((left, right) => (left.id ?? 0) - (right.id ?? 0))
  const created: ReadingCreated[] = []
  for (const item of pending) {
    if (item.id === undefined) {
      continue
    }
    try {
      const result = await createReading(token, {
        serviceLocationId: item.serviceLocationId,
        readDate: item.readDate,
        registerValue: item.readType === 'no_access' || item.readType === 'meter_broken' ? null : item.registerValue,
        readerNote: item.readerNote,
        source: 'route',
        readType: item.readType ?? 'regular',
      })
      await deleteCapture(item.id)
      created.push(result)
    } catch (caught) {
      if (caught instanceof ApiError && caught.code === 'reading_exists') {
        await markExists(item.id)
        continue
      }
      if (caught instanceof ApiError && caught.status === 401) {
        return { created, note: 'Sign in again to send readings saved on this phone.' }
      }
      if (isNetworkError(caught)) {
        return { created, note: null }
      }
      return { created, note: readingErrorMessage(caught) }
    }
  }
  return { created, note: null as string | null }
}

async function storeSiblingRoutes(token: string, tenantId: string, walk: RouteWalk) {
  await Promise.all(
    walk.routes
      .filter((name) => name !== walk.route)
      .map(async (name) => {
        try {
          const other = await getRouteWalk(token, name)
          await putBook(tenantId, other)
        } catch {
          return
        }
      }),
  )
}

async function releaseEntered(tenantId: string, walk: RouteWalk) {
  const entered = new Set(
    walk.stops.filter((stop) => stop.enteredToday).map((stop) => stop.serviceLocationId),
  )
  const captures = await listCaptures(tenantId)
  for (const item of captures) {
    if (item.id !== undefined && item.readDate === walk.readDate && entered.has(item.serviceLocationId)) {
      await deleteCapture(item.id)
    }
  }
}

function isNetworkError(error: unknown) {
  return error instanceof TypeError
}

function database() {
  if (typeof indexedDB === 'undefined') {
    return Promise.reject(new Error('This phone cannot store the route.'))
  }
  if (!opening) {
    opening = openDatabase().catch((error: unknown) => {
      opening = null
      throw error
    })
  }
  return opening
}

function openDatabase() {
  return new Promise<IDBDatabase>((resolve, reject) => {
    const request = indexedDB.open(dbName, dbVersion)
    request.onupgradeneeded = () => {
      const db = request.result
      if (!db.objectStoreNames.contains('books')) {
        db.createObjectStore('books', { keyPath: 'key' })
      }
      if (!db.objectStoreNames.contains('captures')) {
        db.createObjectStore('captures', { keyPath: 'id', autoIncrement: true })
      }
    }
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error ?? new Error('This phone cannot store the route.'))
  })
}

async function putBook(tenantId: string, walk: RouteWalk) {
  const record: StoredBook = {
    key: bookKey(tenantId, walk.readDate, walk.route),
    tenantId,
    savedAt: new Date().toISOString(),
    walk,
  }
  const db = await database()
  await write(db, 'books', (store) => {
    store.put(record)
  })
}

async function listBooks() {
  const db = await database()
  return read<StoredBook[]>(db, 'books', (store) => store.getAll())
}

async function addCapture(record: RouteCapture) {
  const db = await database()
  const key = await writeResult(db, 'captures', (store) => store.add(record))
  if (typeof key !== 'number') {
    throw new Error('This phone cannot store the route.')
  }
  return key
}

async function listCaptures(tenantId: string) {
  const db = await database()
  const rows = await read<RouteCapture[]>(db, 'captures', (store) => store.getAll())
  return rows
    .filter((item) => item.tenantId === tenantId)
    .sort((left, right) => (left.id ?? 0) - (right.id ?? 0))
}

async function deleteCapture(id: number) {
  const db = await database()
  await write(db, 'captures', (store) => {
    store.delete(id)
  })
}

async function markExists(id: number) {
  const db = await database()
  const rows = await read<RouteCapture[]>(db, 'captures', (store) => store.getAll())
  const current = rows.find((item) => item.id === id)
  if (!current) {
    return
  }
  await write(db, 'captures', (store) => {
    store.put({ ...current, disposition: 'exists' })
  })
}

function read<T>(db: IDBDatabase, storeName: string, query: (store: IDBObjectStore) => IDBRequest<T>) {
  return new Promise<T>((resolve, reject) => {
    const tx = db.transaction(storeName, 'readonly')
    const request = query(tx.objectStore(storeName))
    tx.oncomplete = () => resolve(request.result)
    tx.onerror = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
    tx.onabort = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
  })
}

function write(db: IDBDatabase, storeName: string, change: (store: IDBObjectStore) => void) {
  return new Promise<void>((resolve, reject) => {
    const tx = db.transaction(storeName, 'readwrite')
    change(tx.objectStore(storeName))
    tx.oncomplete = () => resolve()
    tx.onerror = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
    tx.onabort = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
  })
}

function writeResult(db: IDBDatabase, storeName: string, change: (store: IDBObjectStore) => IDBRequest<IDBValidKey>) {
  return new Promise<IDBValidKey>((resolve, reject) => {
    const tx = db.transaction(storeName, 'readwrite')
    const request = change(tx.objectStore(storeName))
    tx.oncomplete = () => resolve(request.result)
    tx.onerror = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
    tx.onabort = () => reject(tx.error ?? new Error('This phone cannot store the route.'))
  })
}
