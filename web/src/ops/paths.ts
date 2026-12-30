export const opsHome = '/ops'

export const opsPaths = {
  dashboard: '/ops',
  meters: '/ops/meters',
  metersDirectory: '/ops/meters/directory',
  metersRoute: '/ops/meters/route',
  metersImport: '/ops/meters/import',
  accounts: '/ops/accounts',
  accountNew: '/ops/accounts/new',
  account: (id: number | string) => `/ops/accounts/${id}`,
  locations: '/ops/locations',
  locationNew: '/ops/locations/new',
  location: (id: number | string) => `/ops/locations/${id}`,
  transfer: '/ops/transfer',
  billing: '/ops/billing',
  billingTab: (tab: string) => `/ops/billing/${tab}`,
  network: '/ops/network',
  documents: '/ops/documents',
  audit: '/ops/audit',
  settings: '/ops/settings',
  profile: '/ops/profile',
} as const

export const staffLoginPath = '/staff/login'
