import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useCallback, useEffect, useState } from 'react'
import { kitchenApi } from '../api/client'
import type { Ticket } from '../api/types'

export type Connection = 'connecting' | 'live' | 'reconnecting' | 'offline'

/**
 * The kitchen board's data (step 5.5): the tickets, kept current by the server's push instead of polling.
 * 1. Load the list over HTTP. 2. Listen to the hub's TicketChanged and insert or replace the ticket by id.
 * 3. After a reconnection, load the list again: pushes sent while disconnected are not replayed.
 * Actions (start, ready) go through the HTTP API; the board only listens.
 */
export function useKitchenBoard() {
  const [tickets, setTickets] = useState<Ticket[]>([])
  const [connection, setConnection] = useState<Connection>('connecting')

  const reload = useCallback(() => {
    kitchenApi.getTickets().then(setTickets).catch(() => undefined)
  }, [])

  useEffect(() => {
    const hub = new HubConnectionBuilder()
      .withUrl('/hubs/kitchen') // relative: the same origin as the page (Vite proxy / nginx), WebSockets when available
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    hub.on('TicketChanged', (ticket: Ticket) =>
      setTickets((current) => {
        const known = current.some((existing) => existing.id === ticket.id)
        return known ? current.map((existing) => (existing.id === ticket.id ? ticket : existing)) : [...current, ticket]
      }),
    )
    hub.onreconnecting(() => setConnection('reconnecting'))
    hub.onreconnected(() => {
      setConnection('live')
      reload()
    })
    hub.onclose(() => setConnection('offline'))

    // Subscribe first, then load: a ticket pushed while the list is loading is not lost (the push wins by id).
    hub
      .start()
      .then(() => {
        if (hub.state === HubConnectionState.Connected) {
          setConnection('live')
        }
      })
      .catch(() => setConnection('offline'))
    reload()

    return () => {
      void hub.stop()
    }
  }, [reload])

  return { tickets, connection }
}
