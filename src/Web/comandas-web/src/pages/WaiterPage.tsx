import { useCallback, useEffect, useState } from 'react'
import { menuApi, ordersApi } from '../api/client'
import { ApiError } from '../api/http'
import type { MenuItem, Order } from '../api/types'
import { isFinal } from '../format'
import MenuList from '../waiter/MenuList'
import OrderPanel from '../waiter/OrderPanel'

const POLL_MS = 3000

/**
 * The waiter's view (step 5.4). Smart component: it owns the state and the API calls; MenuList and OrderPanel only
 * render and report clicks. After every action it re-reads the order, so the screen always shows the server's truth.
 */
export default function WaiterPage() {
  const [menu, setMenu] = useState<MenuItem[]>([])
  const [table, setTable] = useState('')
  const [order, setOrder] = useState<Order | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    menuApi.getMenu().then(setMenu).catch(() => setError('The menu could not be loaded.'))
  }, [])

  /** Runs an action, then reloads the order; a rejected action shows the server's reason. */
  const run = useCallback(async (action: () => Promise<unknown>, orderId: string) => {
    setBusy(true)
    setError(null)
    try {
      await action()
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : 'Something went wrong.')
    } finally {
      setOrder(await ordersApi.get(orderId).catch(() => null))
      setBusy(false)
    }
  }, [])

  // Follow the status: the kitchen moves the order forward through events the waiter does not trigger.
  useEffect(() => {
    if (!order || order.status === 'Created' || isFinal(order.status)) {
      return
    }

    const timer = setInterval(() => {
      ordersApi.get(order.id).then(setOrder).catch(() => undefined)
    }, POLL_MS)
    return () => clearInterval(timer)
  }, [order])

  async function openTable(event: React.FormEvent) {
    event.preventDefault()
    const tableNumber = Number(table)
    setError(null)
    try {
      // Resume the table's open order if there is one; otherwise start a new one.
      const open = (await ordersApi.list({ tableNumber })).find((existing) => !isFinal(existing.status))
      const id = open?.id ?? (await ordersApi.create(tableNumber)).id
      setOrder(await ordersApi.get(id))
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : 'The order could not be opened.')
    }
  }

  return (
    <section>
      <h1>Waiter</h1>
      <form className="table-picker" onSubmit={openTable}>
        <label>
          Table
          <input type="number" min="1" max="999" required value={table} onChange={(event) => setTable(event.target.value)} />
        </label>
        <button type="submit">Open</button>
        {order && isFinal(order.status) && <span className="muted">This order is closed: open the table again for a new one.</span>}
      </form>

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}

      {order && (
        <div className="waiter-grid">
          <MenuList
            menu={menu}
            canAdd={order.status === 'Created' && !busy}
            onAdd={(item) => run(() => ordersApi.addItem(order.id, item.id, 1), order.id)}
          />
          <OrderPanel
            order={order}
            busy={busy}
            onChangeQuantity={(lineId, quantity) => run(() => ordersApi.changeQuantity(order.id, lineId, quantity), order.id)}
            onRemoveLine={(lineId) => run(() => ordersApi.removeLine(order.id, lineId), order.id)}
            onApplyDiscount={(percentage) => run(() => ordersApi.applyDiscount(order.id, percentage), order.id)}
            onConfirm={() => run(() => ordersApi.confirm(order.id), order.id)}
            onDeliver={() => run(() => ordersApi.deliver(order.id), order.id)}
            onCancel={() => run(() => ordersApi.cancel(order.id), order.id)}
          />
        </div>
      )}
    </section>
  )
}
