// Typed contracts (step 5.3): the shapes the services return, written once and checked by the compiler everywhere
// they are used. They mirror the C# DTOs (camelCase, as ASP.NET serializes them); when a DTO changes, this file
// changes with it. Ids are GUID strings; money is a number in the order's currency.

/** Menu service: GET /api/menu. `kind` is "Dish" or "Combo". */
export interface MenuItem {
  id: string
  name: string
  kind: 'Dish' | 'Combo'
  price: number
  currency: string
  canBeOrdered: boolean
  isTwoForOneEligible: boolean
}

/** The order lifecycle (State pattern in Orders.Domain). */
export type OrderStatus = 'Created' | 'Confirmed' | 'InPreparation' | 'Ready' | 'Delivered' | 'Cancelled'

export interface OrderLine {
  id: string
  menuItemId: string
  itemName: string
  unitPrice: number
  quantity: number
  lineTotal: number
}

/** Orders service: GET /api/orders/{id}. */
export interface Order {
  id: string
  tableNumber: number
  status: OrderStatus
  currency: string
  subtotal: number
  discountDescription: string | null
  discountAmount: number
  total: number
  lines: OrderLine[]
}

export type TicketStatus = 'Pending' | 'InPreparation' | 'Ready' | 'Cancelled'

export interface TicketItem {
  menuItemId: string
  name: string
  quantity: number
}

/** Kitchen service: GET /api/kitchen/tickets, and the payload of the hub's TicketChanged message. */
export interface Ticket {
  id: string
  orderId: string
  tableNumber: number
  status: TicketStatus
  receivedAt: string
  startedAt: string | null
  readyAt: string | null
  cancelledAt: string | null
  items: TicketItem[]
}

/**
 * RFC 9457 ProblemDetails: the ONE error shape every service returns (step 2.11). `errors` comes with validation
 * failures (400), field name → messages.
 */
export interface ProblemDetails {
  type?: string
  title: string
  status: number
  detail?: string
  traceId?: string
  errors?: Record<string, string[]>
}
