import { useEffect, useState } from 'react'
import { formatAddress } from '../api/directory.ts'
import {
  createReading,
  getRouteWalk,
  readingErrorMessage,
  type ReadingCreated,
  type RouteWalk,
} from '../api/readings.ts'
import { useAuth } from '../auth/auth-context.ts'
import { ReadingForm } from './ReadingForm.tsx'
import { formatReadDate, formatRegister } from './reading-check.ts'

function routeLabel(route: string) {
  return route.length === 0 ? 'No route' : `Route ${route}`
}

export function RoutePage() {
  const { session } = useAuth()
  const token = session?.token ?? ''
  const [route, setRoute] = useState<string | undefined>(undefined)
  const [walk, setWalk] = useState<RouteWalk | null>(null)
  const [index, setIndex] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [saved, setSaved] = useState<ReadingCreated | null>(null)

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    void (async () => {
      try {
        const next = await getRouteWalk(token, route)
        if (!active) {
          return
        }
        setWalk(next)
      } catch (caught) {
        if (!active) {
          return
        }
        setWalk(null)
        setError(readingErrorMessage(caught))
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [token, route])

  const stops = walk?.stops ?? []
  const stop = stops[index] ?? null

  function chooseRoute(next: string) {
    setSaved(null)
    setSaveError(null)
    setIndex(0)
    setRoute(next)
  }

  function go(nextIndex: number) {
    setSaved(null)
    setSaveError(null)
    setIndex(nextIndex)
  }

  async function onSave(value: { registerValue: number; readerNote: string }) {
    if (!walk || !stop) {
      return
    }
    setPending(true)
    setSaveError(null)
    try {
      const created = await createReading(token, {
        serviceLocationId: stop.serviceLocationId,
        readDate: walk.readDate,
        registerValue: value.registerValue,
        readerNote: value.readerNote.length === 0 ? null : value.readerNote,
        source: 'route',
      })
      setSaved(created)
      setWalk((current) =>
        current
          ? {
              ...current,
              stops: current.stops.map((item) =>
                item.serviceLocationId === stop.serviceLocationId
                  ? {
                      ...item,
                      enteredToday: {
                        id: created.id,
                        registerValue: created.registerValue,
                        status: created.status,
                      },
                    }
                  : item,
              ),
            }
          : current,
      )
    } catch (caught) {
      setSaveError(readingErrorMessage(caught))
    } finally {
      setPending(false)
    }
  }

  return (
    <section className="page route-walk">
      <div className="route-head">
        <h1>Read route</h1>
        {walk && walk.routes.length > 1 ? (
          <label className="route-pick">
            Route
            <select
              value={walk.route}
              onChange={(event) => chooseRoute(event.target.value)}
            >
              {walk.routes.map((item) => (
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
      <p className="lede">
        Walk the route and enter the number on the dial. The last reading stays on screen. A lower number, or one much
        higher than recent use, is saved as suspect.
      </p>
      {loading ? <p className="hint">Loading the route…</p> : null}
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {walk && !loading && stops.length === 0 ? (
        <p className="hint">No meters are installed on this route.</p>
      ) : null}
      {walk && stop ? (
        <>
          <p className="hint count">
            Stop {index + 1} of {stops.length}
            {walk.readDate ? ` · ${formatReadDate(walk.readDate)}` : ''}
          </p>
          <h2>
            {stop.locationCode}{' '}
            <span className="muted">
              {formatAddress(stop.streetAddress, stop.unit, stop.city, stop.state, stop.zip)}
            </span>
          </h2>
          <p className="hint">
            Meter {stop.serialNo}
            {stop.meterUnit ? ` · ${stop.meterUnit}` : ''}
          </p>
          {stop.enteredToday ? (
            <div className="reading-card">
              <p className="eyebrow">Today's reading</p>
              <p className="dial">{formatRegister(stop.enteredToday.registerValue)}</p>
              {stop.enteredToday.status === 'suspect' ? <p className="warning">Saved as suspect.</p> : <p className="saved">Saved.</p>}
              {saved && saved.serviceLocationId === stop.serviceLocationId
                ? saved.warnings.map((warning) => (
                    <p className="warning" role="alert" key={warning.code}>
                      {warning.message}
                    </p>
                  ))
                : null}
            </div>
          ) : (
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
        </>
      ) : null}
    </section>
  )
}
