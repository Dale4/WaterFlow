import { useEffect, useState } from 'react'
import { formatAddress } from '../api/directory.ts'
import type { ReadingCreated } from '../api/readings.ts'
import { useAuth } from '../auth/auth-context.ts'
import { ReadingForm } from './ReadingForm.tsx'
import { formatReadDate, formatRegister } from './reading-check.ts'
import { captureFor, pacificToday, queueText } from './route-book.ts'
import {
  keepReadingQueued,
  loadRouteBookQueued,
  syncRouteBookQueued,
  rememberedRoute,
  rememberRoute,
  type RouteBookView,
} from './route-book-store.ts'

function routeLabel(route: string) {
  return route.length === 0 ? 'No route' : `Route ${route}`
}

export function RoutePage() {
  const { session } = useAuth()
  const token = session?.token ?? ''
  const tenantId = session?.tenantId ?? null
  const [route, setRoute] = useState<string | undefined>(() => rememberedRoute())
  const [view, setView] = useState<RouteBookView | null>(null)
  const [index, setIndex] = useState(0)
  const [loading, setLoading] = useState(true)
  const [pending, setPending] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [acked, setAcked] = useState<ReadingCreated[]>([])
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    let active = true
    void (async () => {
      try {
        const next = await loadRouteBookQueued({ token, tenantId, route })
        if (!active) {
          return
        }
        setView(next)
        if (next.created.length > 0) {
          setAcked(next.created)
        }
        setIndex((current) => {
          const count = next.walk?.stops.length ?? 0
          if (count === 0) {
            return 0
          }
          return Math.min(current, count - 1)
        })
      } catch (caught) {
        if (!active) {
          return
        }
        setView({
          walk: null,
          captures: [],
          offline: true,
          error: caught instanceof Error ? caught.message : 'This phone cannot store the route.',
          note: null,
          routeNames: [],
          ownerId: null,
          created: [],
        })
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token, tenantId, route, reloadKey])

  useEffect(() => {
    function onOnline() {
      setReloadKey((current) => current + 1)
    }
    window.addEventListener('online', onOnline)
    return () => window.removeEventListener('online', onOnline)
  }, [])

  const walk = view?.walk ?? null
  const stops = walk?.stops ?? []
  const stop = stops[index] ?? null
  const today = pacificToday()
  const accepting = walk !== null && walk.readDate === today
  const phone = walk && stop ? captureFor(view?.captures ?? [], stop.serviceLocationId, walk.readDate) : undefined
  const serverSaved = stop ? acked.find((item) => item.serviceLocationId === stop.serviceLocationId) : undefined
  const selected = walk?.route ?? route
  const routeNames = view?.routeNames ?? []
  const choices =
    selected !== undefined && !routeNames.includes(selected) ? [selected, ...routeNames] : routeNames
  const pendingCount = (view?.captures ?? []).filter((item) => item.disposition === 'pending').length
  const waiting = queueText(pendingCount)
  const readCount = stops.filter((item) => item.enteredToday || captureFor(view?.captures ?? [], item.serviceLocationId, walk?.readDate ?? '')).length

  function chooseRoute(next: string) {
    setSaveError(null)
    setAcked([])
    setIndex(0)
    setRoute(next)
    rememberRoute(next)
  }

  function go(nextIndex: number) {
    setSaveError(null)
    setAcked([])
    setIndex(nextIndex)
  }

  async function onSave(value: {
    registerValue: number
    readerNote: string
    readType: 'regular' | 'estimated' | 'no_access' | 'meter_broken'
  }) {
    if (!walk || !stop || !view?.ownerId) {
      return
    }
    if (walk.readDate !== pacificToday()) {
      setSaveError('Connect and open the route to download today.')
      return
    }
    setPending(true)
    setSaveError(null)
    try {
      await keepReadingQueued({
        tenantId: view.ownerId,
        route: walk.route,
        readDate: walk.readDate,
        serviceLocationId: stop.serviceLocationId,
        registerValue: value.registerValue,
        readType: value.readType,
        readerNote: value.readerNote.length === 0 ? null : value.readerNote,
        lastRegister: stop.lastRegister,
        registerDigits: stop.registerDigits,
        recentHigh: stop.recentHigh,
      })
      const unread = (item: (typeof stops)[number], stopIndex: number) =>
        stopIndex !== index &&
        !item.enteredToday &&
        !captureFor(view.captures, item.serviceLocationId, walk.readDate)
      const nextUnread = stops.findIndex((item, stopIndex) => stopIndex > index && unread(item, stopIndex))
      const wrapped = nextUnread >= 0 ? nextUnread : stops.findIndex((item, stopIndex) => unread(item, stopIndex))
      if (wrapped >= 0) {
        setIndex(wrapped)
      }
      setReloadKey((current) => current + 1)
    } catch (caught) {
      setSaveError(caught instanceof Error ? caught.message : 'This reading could not be saved on this phone.')
    } finally {
      setPending(false)
    }
  }

  async function syncNow() {
    if (!token || !tenantId) {
      return
    }
    setPending(true)
    setSaveError(null)
    try {
      await syncRouteBookQueued(token, tenantId)
      setReloadKey((current) => current + 1)
    } catch (caught) {
      setSaveError(caught instanceof Error ? caught.message : 'Readings could not be sent.')
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="page">
      <div className="route-head">
        <h1>Route walk{walk ? ` · ${formatReadDate(walk.readDate)}` : ''}</h1>
        {choices.length > 1 ? (
          <label className="route-pick">
            Route
            <select value={selected ?? ''} onChange={(event) => chooseRoute(event.target.value)}>
              {choices.map((item) => (
                <option key={item.length === 0 ? 'none' : item} value={item}>
                  {routeLabel(item)}
                </option>
              ))}
            </select>
          </label>
        ) : walk ? (
          <p className="hint">{routeLabel(walk.route)}</p>
        ) : null}
      </div>
      <div className="toolbar">
        <p className="hint">
          {view?.offline ? 'Offline' : 'Online'}
          {pendingCount > 0 ? ` · ${pendingCount} waiting to sync` : ''}
        </p>
        <button type="button" className="secondary" disabled={pending || pendingCount === 0} onClick={() => void syncNow()}>
          Sync
        </button>
      </div>
      <p className="lede">
        Walk the route and enter the number on the dial. The last reading stays on screen. A lower number, or one much
        higher than recent use, is saved as suspect. Readings stay on this phone until they can be sent.
      </p>
      {loading && !view ? <p className="hint">Loading the route…</p> : null}
      {view?.error ? (
        <p className="error" role="alert">
          {view.error}
        </p>
      ) : null}
      {waiting ? <p className="hint">{waiting}</p> : null}
      {view?.note ? (
        <p className="error" role="alert">
          {view.note}
        </p>
      ) : null}
      {walk && accepting && view?.offline ? (
        <p className="hint">Working from the route saved on this phone.</p>
      ) : null}
      {walk && !accepting ? (
        <p className="hint">
          This route is from {formatReadDate(walk.readDate)}. Connect and open the route to download today.
        </p>
      ) : null}
      {walk && !loading && stops.length === 0 ? <p className="hint">No meters are installed on this route.</p> : null}
      {walk && stop ? (
        <div className="route-layout">
          <div className="route-stops">
            <p className="hint">Route order</p>
            {stops.map((item, stopIndex) => (
              <button
                key={item.serviceLocationId}
                type="button"
                className={stopIndex === index ? 'on' : undefined}
                onClick={() => go(stopIndex)}
              >
                <span>
                  {stopIndex + 1}. {item.locationCode}
                </span>
                <span className="hint">
                  {item.enteredToday
                    ? item.enteredToday.status === 'no_access'
                      ? 'No access'
                      : item.enteredToday.status === 'meter_broken' || item.enteredToday.status === 'suspect'
                        ? 'Flagged'
                        : 'Read'
                    : captureFor(view?.captures ?? [], item.serviceLocationId, walk.readDate)
                      ? 'Saved'
                      : 'Unread'}
                </span>
              </button>
            ))}
          </div>
          <div className="route-current">
          <p className="hint count">
            {readCount} of {stops.length} read · Stop {index + 1} of {stops.length}
            {walk.readDate ? ` · ${formatReadDate(walk.readDate)}` : ''}
          </p>
          <div className="progress" aria-hidden="true">
            <div style={{ width: `${stops.length === 0 ? 0 : Math.round((readCount / stops.length) * 100)}%` }} />
          </div>
          <h2>
            {stop.customerName || stop.locationCode}{' '}
            <span className="muted">
              {formatAddress(stop.streetAddress, stop.unit, stop.city, stop.state, stop.zip)}
            </span>
          </h2>
          <p className="hint">
            {stop.accountNumber ? `${stop.accountNumber} · ` : ''}
            Meter {stop.serialNo}
            {stop.meterUnit ? ` · ${stop.meterUnit}` : ''}
          </p>
          <div className="route-months">
            <div>
              <p className="hint">Two months ago</p>
              <strong>{stop.previous2Register === null ? '—' : formatRegister(stop.previous2Register)}</strong>
            </div>
            <div>
              <p className="hint">Last month</p>
              <strong>{stop.previous1Register === null ? '—' : formatRegister(stop.previous1Register)}</strong>
            </div>
            <div>
              <p className="hint">Normal use</p>
              <strong>{stop.normalUsage === null ? '—' : formatRegister(stop.normalUsage)}</strong>
            </div>
          </div>
          {stop.enteredToday ? (
            <div className="reading-card">
              <p className="eyebrow">{accepting ? "Today's reading" : 'Reading'}</p>
              <p className="dial">{formatRegister(stop.enteredToday.registerValue)}</p>
              {stop.enteredToday.status === 'suspect' ? (
                <p className="warning">Saved as suspect.</p>
              ) : (
                <p className="saved">Saved.</p>
              )}
              {serverSaved?.warnings.map((warning) => (
                <p className="warning" role="alert" key={warning.code}>
                  {warning.message}
                </p>
              ))}
            </div>
          ) : phone ? (
            <div className="reading-card">
              <p className="eyebrow">{accepting ? "Today's reading" : 'Reading'}</p>
              <p className="dial">{formatRegister(phone.registerValue)}</p>
              {phone.disposition === 'exists' ? (
                <p className="warning">This location already has a reading on that date.</p>
              ) : (
                <p className="saved">Saved on this phone.</p>
              )}
              {phone.disposition === 'pending'
                ? phone.warnings.map((warning) => (
                    <p className="warning" role="alert" key={warning.code}>
                      {warning.message}
                    </p>
                  ))
                : null}
              {phone.disposition === 'pending' ? (
                <p className="hint">It sends when you are back in range and signed in.</p>
              ) : null}
            </div>
          ) : accepting ? (
            <ReadingForm
              key={stop.serviceLocationId}
              readDate={walk.readDate}
              dateEditable={false}
              showDateLine
              meterUnit={stop.meterUnit}
              registerDigits={stop.registerDigits}
              baseline={{
                lastRegister: stop.lastRegister,
                lastReadAt: stop.lastReadAt,
                lastKind: stop.lastKind,
                recentHigh: stop.recentHigh,
              }}
              pending={pending}
              large
              onSave={onSave}
            />
          ) : (
            <div className="reading-card">
              <p className="eyebrow">{stop.lastKind === 'install' ? 'Install reading' : 'Last reading'}</p>
              <p className="dial">{stop.lastRegister === null ? 'None yet' : formatRegister(stop.lastRegister)}</p>
              {stop.lastReadAt ? <p className="hint">{formatReadDate(stop.lastReadAt)}</p> : null}
            </div>
          )}
          {saveError ? (
            <p className="error" role="alert">
              {saveError}
            </p>
          ) : null}
          <div className="route-actions">
            <button type="button" className="secondary" disabled={index === 0} onClick={() => go(index - 1)}>
              Back
            </button>
            <button
              type="button"
              className="secondary"
              disabled={index >= stops.length - 1}
              onClick={() => go(index + 1)}
            >
              Next
            </button>
          </div>
          </div>
        </div>
      ) : null}
    </section>
  )
}
