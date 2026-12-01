import { NavLink, Route, Routes } from 'react-router'
import HomePage from './pages/HomePage'
import KitchenPage from './pages/KitchenPage'
import WaiterPage from './pages/WaiterPage'

/** The shell: one header, and one view per role. Each view talks to the services only through api/client.ts. */
export default function App() {
  return (
    <>
      <header className="app-header">
        <NavLink to="/" className="brand">Comandas</NavLink>
        <nav>
          <NavLink to="/waiter">Waiter</NavLink>
          <NavLink to="/kitchen">Kitchen</NavLink>
        </nav>
      </header>
      <main>
        <Routes>
          <Route index element={<HomePage />} />
          <Route path="waiter" element={<WaiterPage />} />
          <Route path="kitchen" element={<KitchenPage />} />
          <Route path="*" element={<p>Page not found.</p>} />
        </Routes>
      </main>
    </>
  )
}
