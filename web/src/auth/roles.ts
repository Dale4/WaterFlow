export type ConsoleSection =
  | 'dashboard'
  | 'meters'
  | 'customers'
  | 'billing'
  | 'gateways'
  | 'documents'
  | 'audit'
  | 'settings'

export type SectionAccess = 'full' | 'view' | 'none'

const matrix: Record<string, Record<ConsoleSection, SectionAccess>> = {
  Operator: {
    dashboard: 'full',
    meters: 'full',
    customers: 'full',
    billing: 'full',
    gateways: 'full',
    documents: 'full',
    audit: 'full',
    settings: 'full',
  },
  Board: {
    dashboard: 'view',
    meters: 'view',
    customers: 'view',
    billing: 'view',
    gateways: 'view',
    documents: 'view',
    audit: 'view',
    settings: 'none',
  },
  BillingClerk: {
    dashboard: 'view',
    meters: 'view',
    customers: 'full',
    billing: 'full',
    gateways: 'none',
    documents: 'none',
    audit: 'none',
    settings: 'none',
  },
}

export function canWrite(role: string | null | undefined) {
  return role === 'Operator' || role === 'BillingClerk'
}

export function canAccessConsole(role: string | null | undefined) {
  return role === 'Operator' || role === 'Board' || role === 'BillingClerk'
}

export function sectionAccess(role: string | null | undefined, section: ConsoleSection): SectionAccess {
  if (!role) {
    return 'none'
  }
  return matrix[role]?.[section] ?? 'none'
}

export function canOpenSection(role: string | null | undefined, section: ConsoleSection) {
  return sectionAccess(role, section) !== 'none'
}

export function isViewOnly(role: string | null | undefined, section: ConsoleSection) {
  return sectionAccess(role, section) === 'view'
}

export function canManageDocuments(role: string | null | undefined) {
  return role === 'Operator'
}

export function canWriteCustomers(role: string | null | undefined) {
  return role === 'Operator' || role === 'BillingClerk'
}

export function canWriteMeters(role: string | null | undefined) {
  return role === 'Operator'
}

export function roleLabel(role: string | null | undefined) {
  if (role === 'BillingClerk') {
    return 'Billing clerk'
  }
  return role && role.length > 0 ? role : 'Staff'
}
