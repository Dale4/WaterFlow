export type HostKind = 'platform' | 'tenant' | 'unknown'

export type HostContext =
  | { kind: 'platform' }
  | { kind: 'tenant'; slug: string }
  | { kind: 'unknown' }

const platformHosts = new Set([
  'waterflowsys.com',
  'www.waterflowsys.com',
  'dev.waterflowsys.com',
  'waterflowsys.localhost',
  'localhost',
])

export function readHost(hostname = window.location.hostname): HostContext {
  const host = hostname.trim().replace(/\.$/, '').toLowerCase()
  if (platformHosts.has(host)) {
    return { kind: 'platform' }
  }

  const slug =
    tenantSlug(host, '.dev.waterflowsys.com') ??
    tenantSlug(host, '.waterflowsys.com') ??
    tenantSlug(host, '.localhost')
  if (slug) {
    return { kind: 'tenant', slug }
  }

  return { kind: 'unknown' }
}

function tenantSlug(host: string, suffix: string): string | null {
  if (!host.endsWith(suffix)) {
    return null
  }
  const slug = host.slice(0, -suffix.length)
  if (slug.length === 0 || slug.includes('.')) {
    return null
  }
  return slug
}
