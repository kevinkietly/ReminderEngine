import { Link } from 'react-router'
import { api } from '../api/client'
import { useApi } from '../api/useApi'
import { DeleteButton } from './DeleteButton'
import { ErrorBox } from './ErrorBox'

export function ItemsPage() {
  const [state, reload] = useApi(api.listItems)

  return (
    <section>
      <header className="page-header">
        <h1>Items</h1>
        <div className="actions">
          <button type="button" className="secondary" onClick={reload}>
            Refresh
          </button>
          <Link className="button" to="/items/new">
            New item
          </Link>
        </div>
      </header>
      <p className="muted">
        Things with dates that rules look at. Every enabled rule is checked against every item. Deleting an item stops its reminders; messages already sent stay in the log.
      </p>

      {state.status === 'loading' && <p className="muted">Loading items…</p>}
      {state.status === 'error' && <ErrorBox error={state.error} />}
      {state.status === 'ok' && state.data.length === 0 && (
        <p className="empty">
          No items yet. <Link to="/items/new">Add the first one</Link>.
        </p>
      )}
      {state.status === 'ok' && state.data.length > 0 && (
        <table>
          <thead>
            <tr>
              <th>Title</th>
              <th>Owner</th>
              <th>Dates</th>
              <th>
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {state.data.map((item) => (
              <tr key={item.id}>
                <td>
                  <strong>{item.title}</strong>
                </td>
                <td>
                  {item.owner.name}
                  {item.owner.email && <div className="muted small">{item.owner.email}</div>}
                  {item.owner.phone && <div className="muted small">{item.owner.phone}</div>}
                </td>
                <td>
                  {Object.keys(item.dates).length === 0 && <span className="muted">none</span>}
                  {Object.entries(item.dates).map(([field, date]) => (
                    <div key={field}>
                      <span className="muted">{field}:</span> {date}
                    </div>
                  ))}
                </td>
                <td>
                  <DeleteButton
                    name={item.title}
                    onDelete={async () => {
                      await api.deleteItem(item.id)
                      reload()
                    }}
                  />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}
