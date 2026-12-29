import { useEffect, useState } from 'react'
import { documentErrorMessage, listDocuments, type SiteDocument } from '../api/documents.ts'

export function useDocuments(enabled = true) {
  const [documents, setDocuments] = useState<SiteDocument[]>([])
  const [loading, setLoading] = useState(enabled)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    if (!enabled) {
      setDocuments([])
      setLoading(false)
      setError(null)
      return
    }
    let active = true
    setLoading(true)
    setError(null)
    void (async () => {
      try {
        const rows = await listDocuments()
        if (active) {
          setDocuments(rows)
        }
      } catch (caught) {
        if (active) {
          setError(documentErrorMessage(caught))
        }
      } finally {
        if (active) {
          setLoading(false)
        }
      }
    })()
    return () => {
      active = false
    }
  }, [enabled, reloadKey])

  return {
    documents,
    loading,
    error,
    reload: () => setReloadKey((current) => current + 1),
  }
}
