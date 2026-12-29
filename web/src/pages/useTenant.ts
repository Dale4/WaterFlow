import { useEffect, useState } from 'react'
import { apiFetch } from '../api/client.ts'
import { readHost } from '../host.ts'

export type TenantInfo = {
  name: string
  slug: string
}

export function useTenant() {
  const host = readHost()
  const [tenant, setTenant] = useState<TenantInfo | null>(null)

  useEffect(() => {
    if (host.kind !== 'tenant') {
      return
    }

    let active = true
    void (async () => {
      try {
        const response = await apiFetch('/tenant')
        if (!response.ok) {
          return
        }
        const body = (await response.json()) as { name?: string; slug?: string }
        if (active && body.name && body.slug) {
          setTenant({ name: body.name, slug: body.slug })
        }
      } catch {
        // Public pages still render if the tenant name cannot be loaded.
      }
    })()

    return () => {
      active = false
    }
  }, [host.kind])

  return tenant
}
