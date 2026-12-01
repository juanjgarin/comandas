import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { menuApi } from '../api/client'
import { ApiError } from '../api/http'

type Connection = { state: 'checking' } | { state: 'ok'; items: number } | { state: 'error'; message: string }

/** Pick a role. Also a quick check that the whole path works: browser → proxy → gateway → Menu service. */
export default function HomePage() {
  const [connection, setConnection] = useState<Connection>({ state: 'checking' })

  useEffect(() => {
    menuApi
      .getMenu()
      .then((menu) => setConnection({ state: 'ok', items: menu.length }))
      .catch((error: unknown) =>
        setConnection({ state: 'error', message: error instanceof ApiError ? error.message : 'The gateway is not reachable.' }),
      )
  }, [])

  return (
    <section className="home">
      <h1>Who are you today?</h1>
      <div className="roles">
        <Link to="/waiter" className="role">
          <strong>Waiter</strong>
          <span>Take a table's order, apply discounts, follow it to the table.</span>
        </Link>
        <Link to="/kitchen" className="role">
          <strong>Kitchen</strong>
          <span>See tickets arrive live, start them, mark them ready.</span>
        </Link>
      </div>
      <p className={`status status-${connection.state}`} role="status">
        {connection.state === 'checking' && 'Connecting to the restaurant…'}
        {connection.state === 'ok' && `Connected: ${connection.items} items on the menu.`}
        {connection.state === 'error' && `Not connected: ${connection.message}`}
      </p>
    </section>
  )
}
