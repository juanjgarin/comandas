import { useState } from 'react'
import { kitchenApi } from '../api/client'
import { ApiError } from '../api/http'
import type { Ticket, TicketStatus } from '../api/types'
import { type Connection, useKitchenBoard } from '../kitchen/useKitchenBoard'

const columns: { status: TicketStatus; title: string }[] = [
  { status: 'Pending', title: 'To cook' },
  { status: 'InPreparation', title: 'Cooking' },
  { status: 'Ready', title: 'Ready' },
]

const connectionLabel: Record<Connection, string> = {
  connecting: 'Connecting…',
  live: 'Live',
  reconnecting: 'Reconnecting…',
  offline: 'Offline: reload the page',
}

/** The kitchen's live board (step 5.5): tickets appear and move by themselves as the server pushes them. */
export default function KitchenPage() {
  const { tickets, connection } = useKitchenBoard()
  const [error, setError] = useState<string | null>(null)

  async function act(action: () => Promise<unknown>) {
    setError(null)
    try {
      await action() // no local update: the hub pushes the changed ticket back, like for every other screen
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : 'Something went wrong.')
    }
  }

  const byAge = (a: Ticket, b: Ticket) => a.receivedAt.localeCompare(b.receivedAt)

  return (
    <section>
      <div className="board-head">
        <h1>Kitchen</h1>
        <span className={`live live-${connection}`} role="status">
          {connectionLabel[connection]}
        </span>
      </div>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="board">
        {columns.map((column) => {
          const inColumn = tickets.filter((ticket) => ticket.status === column.status).sort(byAge)
          return (
            <div key={column.status} className="column">
              <h2>
                {column.title} <span className="muted">({inColumn.length})</span>
              </h2>
              {inColumn.map((ticket) => (
                <article key={ticket.id} className="ticket">
                  <strong>Table {ticket.tableNumber}</strong>
                  <ul>
                    {ticket.items.map((item) => (
                      <li key={item.menuItemId}>
                        {item.quantity}× {item.name}
                      </li>
                    ))}
                  </ul>
                  {ticket.status === 'Pending' && (
                    <button type="button" className="primary" onClick={() => act(() => kitchenApi.start(ticket.id))}>
                      Start
                    </button>
                  )}
                  {ticket.status === 'InPreparation' && (
                    <button type="button" className="primary" onClick={() => act(() => kitchenApi.ready(ticket.id))}>
                      Mark ready
                    </button>
                  )}
                </article>
              ))}
            </div>
          )
        })}
      </div>
    </section>
  )
}
