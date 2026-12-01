import type { MenuItem } from '../api/types'
import { formatMoney } from '../format'

interface Props {
  menu: MenuItem[]
  /** Adding is only possible while the order is still being written. */
  canAdd: boolean
  onAdd: (item: MenuItem) => void
}

/** The menu, dishes and combos apart. Presentational: it shows data and reports clicks; it calls no API. */
export default function MenuList({ menu, canAdd, onAdd }: Props) {
  const groups: { title: string; items: MenuItem[] }[] = [
    { title: 'Dishes', items: menu.filter((item) => item.kind === 'Dish') },
    { title: 'Combos', items: menu.filter((item) => item.kind === 'Combo') },
  ]

  return (
    <div className="panel">
      {groups.map((group) => (
        <section key={group.title}>
          <h2>{group.title}</h2>
          <ul className="menu">
            {group.items.map((item) => (
              <li key={item.id}>
                <span className="menu-name">
                  {item.name}
                  {item.isTwoForOneEligible && <span className="badge">2×1</span>}
                </span>
                <span className="menu-price">{formatMoney(item.price, item.currency)}</span>
                <button
                  type="button"
                  onClick={() => onAdd(item)}
                  disabled={!canAdd || !item.canBeOrdered}
                  title={item.canBeOrdered ? undefined : 'Not available right now'}
                >
                  Add
                </button>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  )
}
