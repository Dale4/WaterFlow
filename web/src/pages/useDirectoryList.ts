import { useEffect, useState } from 'react'
import { directoryErrorMessage } from '../api/directory.ts'

export function useDirectoryList<T>(
  token: string,
  query: string,
  load: (token: string, query: string) => Promise<T[]>,
  enabled: boolean,
) {
  const [applied, setApplied] = useState('')
  const [rows, setRows] = useState<T[] | null>(null)
  const [loading, setLoading] = useState(enabled)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const handle = window.setTimeout(() => setApplied(query.trim()), 200)
    return () => window.clearTimeout(handle)
  }, [query])

  useEffect(() => {
    if (!enabled || token === '') {
      return
    }

    let active = true
    setLoading(true)
    setError(null)
    void (async () => {
      try {
        const next = await load(token, applied)
        if (!active) {
          return
        }
        setRows(next)
      } catch (caught) {
        if (!active) {
          return
        }
        setRows(null)
        setError(directoryErrorMessage(caught, 'These records could not be loaded.'))
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()

    return () => {
      active = false
    }
  }, [token, applied, enabled, load])

  return { applied, rows, loading, error }
}
