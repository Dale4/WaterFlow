export type ReadingWarning = {
  code: 'lower' | 'high'
  message: string
}

export type HistoryPoint = {
  meterId: number
  readAt: string
  registerValue: number
  readType: string
  status: string
}

export type ReadingBaseline = {
  lastRegister: number | null
  lastReadAt: string | null
  lastKind: 'reading' | 'install' | 'none'
  recentHigh: number | null
}

const highMultiple = 2.5
const minimumHistory = 3
const historyWindow = 12

const numberFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 4 })

export function formatRegister(value: number) {
  return numberFormat.format(value)
}

export function formatReadDate(iso: string) {
  const [year, month, day] = iso.split('-').map(Number)
  if (!year || !month || !day) {
    return iso
  }
  return new Date(year, month - 1, day).toLocaleDateString('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric',
  })
}

export function parseRegister(text: string) {
  const cleaned = text.trim().replaceAll(',', '')
  if (!/^\d+(\.\d+)?$/.test(cleaned)) {
    return null
  }
  const value = Number(cleaned)
  if (!Number.isFinite(value)) {
    return null
  }
  return value
}

function modulusOf(registerDigits: number | null) {
  if (registerDigits === null || registerDigits < 1 || registerDigits > 9) {
    return null
  }
  let modulus = 1
  for (let i = 0; i < registerDigits; i += 1) {
    modulus *= 10
  }
  return modulus
}

function isRollover(previous: number, next: number, registerDigits: number | null) {
  const modulus = modulusOf(registerDigits)
  if (modulus === null || next >= previous) {
    return false
  }
  return previous * 100 >= modulus * 95
}

function usageBetween(previous: number, next: number, registerDigits: number | null) {
  if (next >= previous) {
    return next - previous
  }
  const modulus = modulusOf(registerDigits)
  if (modulus === null || !isRollover(previous, next, registerDigits)) {
    return null
  }
  return modulus - previous + next
}

export function usagesOf(
  ordered: Array<Pick<HistoryPoint, 'registerValue' | 'readType' | 'status'>>,
  registerDigits: number | null,
) {
  let previous: number | null = null
  const usages: number[] = []
  for (const point of ordered) {
    const reset = point.readType.toLowerCase() === 'initial'
    const usable = point.status.toLowerCase() === 'valid'
    if (!usable && !reset) {
      continue
    }
    if (previous === null || reset) {
      previous = point.registerValue
      continue
    }
    const usage = usageBetween(previous, point.registerValue, registerDigits)
    if (usage !== null) {
      usages.push(usage)
    }
    previous = point.registerValue
  }
  return usages
}

export function recentHighOf(usages: number[]) {
  if (usages.length < minimumHistory) {
    return null
  }
  const window = usages.slice(-historyWindow)
  return Math.max(...window)
}

export function assessReading(
  register: number,
  last: number | null,
  registerDigits: number | null,
  recentHigh: number | null,
) {
  if (last === null || !Number.isFinite(register)) {
    return { usage: null as number | null, rollover: false, warnings: [] as ReadingWarning[] }
  }
  if (register < last && !isRollover(last, register, registerDigits)) {
    return {
      usage: null,
      rollover: false,
      warnings: [
        {
          code: 'lower' as const,
          message: `Lower than the last reading of ${formatRegister(last)}.`,
        },
      ],
    }
  }
  const rollover = register < last
  const modulus = modulusOf(registerDigits)
  const usage = rollover && modulus !== null ? modulus - last + register : register - last
  const warnings: ReadingWarning[] = []
  if (recentHigh !== null && usage > recentHigh * highMultiple) {
    warnings.push({
      code: 'high',
      message: `Usage of ${formatRegister(usage)} is much higher than the recent high of ${formatRegister(recentHigh)}.`,
    })
  }
  return { usage, rollover, warnings }
}

export function contextForDate(
  points: HistoryPoint[],
  meterId: number,
  registerDigits: number | null,
  install: { register: number | null; date: string } | null,
  readDate: string,
): ReadingBaseline {
  const prior = points
    .filter((point) => point.meterId === meterId && point.readAt < readDate)
    .sort((left, right) => left.readAt.localeCompare(right.readAt))
  if (prior.length > 0) {
    const last = prior[prior.length - 1]
    return {
      lastRegister: last.registerValue,
      lastReadAt: last.readAt,
      lastKind: 'reading',
      recentHigh: recentHighOf(usagesOf(prior, registerDigits)),
    }
  }
  if (install && install.register !== null && install.date <= readDate) {
    return {
      lastRegister: install.register,
      lastReadAt: install.date,
      lastKind: 'install',
      recentHigh: null,
    }
  }
  return { lastRegister: null, lastReadAt: null, lastKind: 'none', recentHigh: null }
}
