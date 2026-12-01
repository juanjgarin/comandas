import { post, request } from './http'
import type { MenuItem, Order, OrderStatus, Ticket, TicketStatus } from './types'

// One function per endpoint the screens use, grouped by the service that owns it. The screens never build URLs.

export const menuApi = {
  getMenu: () => request<MenuItem[]>('/api/menu'),
}

export const ordersApi = {
  create: (tableNumber: number) => post<{ id: string }>('/api/orders', { tableNumber }),
  get: (orderId: string) => request<Order>(`/api/orders/${orderId}`),
  list: (filter: { tableNumber?: number; status?: OrderStatus } = {}) =>
    request<Order[]>(`/api/orders${toQuery(filter)}`),
  addItem: (orderId: string, menuItemId: string, quantity: number) =>
    post<{ lineId: string }>(`/api/orders/${orderId}/items`, { menuItemId, quantity }),
  changeQuantity: (orderId: string, lineId: string, quantity: number) =>
    request<void>(`/api/orders/${orderId}/items/${lineId}`, { method: 'PATCH', body: JSON.stringify({ quantity }) }),
  removeLine: (orderId: string, lineId: string) =>
    request<void>(`/api/orders/${orderId}/items/${lineId}`, { method: 'DELETE' }),
  applyDiscount: (orderId: string, manualPercentage?: number) =>
    post(`/api/orders/${orderId}/discount`, { manualPercentage: manualPercentage ?? null }),
  confirm: (orderId: string) => post(`/api/orders/${orderId}/confirm`),
  deliver: (orderId: string) => post(`/api/orders/${orderId}/deliver`),
  cancel: (orderId: string) => post(`/api/orders/${orderId}/cancel`),
}

export const kitchenApi = {
  getTickets: (status?: TicketStatus) => request<Ticket[]>(`/api/kitchen/tickets${toQuery({ status })}`),
  start: (ticketId: string) => post(`/api/kitchen/tickets/${ticketId}/start`),
  ready: (ticketId: string) => post(`/api/kitchen/tickets/${ticketId}/ready`),
}

function toQuery(values: Record<string, string | number | undefined>): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined) {
      query.set(key, String(value))
    }
  }

  const text = query.toString()
  return text ? `?${text}` : ''
}
