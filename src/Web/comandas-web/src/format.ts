import type { OrderStatus } from './api/types'

/** Money as the order's currency, e.g. "12,50 €" (the browser's locale decides the separators). */
export function formatMoney(amount: number, currency: string): string {
  return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount)
}

/** Status names for people ("InPreparation" → "In preparation"). */
export const statusLabel: Record<OrderStatus, string> = {
  Created: 'Being written',
  Confirmed: 'Sent to the kitchen',
  InPreparation: 'In preparation',
  Ready: 'Ready at the pass',
  Delivered: 'Delivered',
  Cancelled: 'Cancelled',
}

/** Statuses after which nothing else will happen to the order. */
export const isFinal = (status: OrderStatus) => status === 'Delivered' || status === 'Cancelled'
