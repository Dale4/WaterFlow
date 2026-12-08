export function canWrite(role: string | null | undefined) {
  return role === 'Operator' || role === 'BillingClerk'
}
