import { Link } from 'react-router'
import { api } from '../api/client'
import { useApi } from '../api/useApi'
import { describeCondition, formatChannel, formatTime } from '../format'
import { DeleteButton } from './DeleteButton'
import { ErrorBox } from './ErrorBox'

export function RulesPage() {
  const [state, reload] = useApi(api.listRules)

  return (
    <section>
      <header className="page-header">
        <h1>Rules</h1>
        <div className="actions">
          <button type="button" className="secondary" onClick={reload}>
            Refresh
          </button>
          <Link className="button" to="/rules/new">
            New rule
          </Link>
        </div>
      </header>

      <p className="muted">Deleting a rule stops it firing; messages it already sent stay in the log.</p>

      {state.status === 'loading' && <p className="muted">Loading rules…</p>}
      {state.status === 'error' && <ErrorBox error={state.error} />}
      {state.status === 'ok' && state.data.length === 0 && (
        <p className="empty">
          No rules yet. <Link to="/rules/new">Create the first one</Link>.
        </p>
      )}
      {state.status === 'ok' && state.data.length > 0 && (
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>When</th>
              <th>Channel</th>
              <th>Sends at</th>
              <th>Status</th>
              <th>
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {state.data.map((rule) => (
              <tr key={rule.id}>
                <td>
                  <strong>{rule.name}</strong>
                  <div className="muted small">{rule.action.template}</div>
                </td>
                <td>{describeCondition(rule.condition)}</td>
                <td>{formatChannel(rule.action.channel)}</td>
                <td>
                  {formatTime(rule.sendAt)}
                  <div className="muted small">{rule.timeZoneId}</div>
                </td>
                <td>
                  <span className={`badge ${rule.isEnabled ? 'badge-ok' : 'badge-off'}`}>
                    {rule.isEnabled ? 'Enabled' : 'Disabled'}
                  </span>
                </td>
                <td>
                  <DeleteButton
                    name={rule.name}
                    onDelete={async () => {
                      await api.deleteRule(rule.id)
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
