import { useState } from 'react'
import type { Order } from '../api/types'
import { formatMoney, isFinal, statusLabel } from '../format'

interface Props {
  order: Order
  busy: boolean
  onChangeQuantity: (lineId: string, quantity: number) => void
  onRemoveLine: (lineId: string) => void
  onApplyDiscount: (manualPercentage?: number) => void
  onConfirm: () => void
  onDeliver: () => void
  onCancel: () => void
}

/**
 * The order as the server returned it. Totals and discounts are the server's numbers, never recalculated here: the
 * rules live in the Orders domain, and the UI only offers the actions that make sense for the current status.
 */
export default function OrderPanel({ order, busy, ...actions }: Props) {
  const [manualPercentage, setManualPercentage] = useState('')
  const editable = order.status === 'Created'
  const money = (amount: number) => formatMoney(amount, order.currency)

  return (
    <div className="panel order">
      <div className="order-head">
        <h2>Table {order.tableNumber}</h2>
        <span className={`pill pill-${order.status}`}>{statusLabel[order.status]}</span>
      </div>

      {order.lines.length === 0 ? (
        <p className="muted">No items yet: add some from the menu.</p>
      ) : (
        <ul className="lines">
          {order.lines.map((line) => (
            <li key={line.id}>
              <span className="line-name">{line.itemName}</span>
              {editable ? (
                <span className="stepper">
                  <button
                    type="button"
                    aria-label={`One less ${line.itemName}`}
                    disabled={busy}
                    onClick={() =>
                      line.quantity > 1 ? actions.onChangeQuantity(line.id, line.quantity - 1) : actions.onRemoveLine(line.id)
                    }
                  >
                    −
                  </button>
                  <span>{line.quantity}</span>
                  <button
                    type="button"
                    aria-label={`One more ${line.itemName}`}
                    disabled={busy}
                    onClick={() => actions.onChangeQuantity(line.id, line.quantity + 1)}
                  >
                    +
                  </button>
                </span>
              ) : (
                <span>× {line.quantity}</span>
              )}
              <span className="line-total">{money(line.lineTotal)}</span>
            </li>
          ))}
        </ul>
      )}

      <dl className="totals">
        <dt>Subtotal</dt>
        <dd>{money(order.subtotal)}</dd>
        {order.discountDescription && (
          <>
            <dt>{order.discountDescription}</dt>
            <dd>−{money(order.discountAmount)}</dd>
          </>
        )}
        <dt className="total">Total</dt>
        <dd className="total">{money(order.total)}</dd>
      </dl>

      {editable && order.lines.length > 0 && (
        <form
          className="discount"
          onSubmit={(event) => {
            event.preventDefault()
            actions.onApplyDiscount(manualPercentage === '' ? undefined : Number(manualPercentage))
          }}
        >
          <label>
            Manual discount (%)
            <input
              type="number"
              min="0"
              max="100"
              step="0.5"
              placeholder="optional"
              value={manualPercentage}
              onChange={(event) => setManualPercentage(event.target.value)}
            />
          </label>
          <button type="submit" disabled={busy}>
            Apply best discount
          </button>
        </form>
      )}

      <div className="actions">
        {editable && (
          <button type="button" className="primary" disabled={busy || order.lines.length === 0} onClick={actions.onConfirm}>
            Confirm and send to the kitchen
          </button>
        )}
        {order.status === 'Ready' && (
          <button type="button" className="primary" disabled={busy} onClick={actions.onDeliver}>
            Delivered to the table
          </button>
        )}
        {(order.status === 'Created' || order.status === 'Confirmed') && (
          <button type="button" className="danger" disabled={busy} onClick={actions.onCancel}>
            Cancel order
          </button>
        )}
        {!isFinal(order.status) && order.status !== 'Created' && (
          <p className="muted">The status updates by itself as the kitchen works.</p>
        )}
      </div>
    </div>
  )
}
