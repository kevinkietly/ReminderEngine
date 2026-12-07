import { api } from '../api/client'
import type { SendStatus } from '../api/types'
import { useApi } from '../api/useApi'
import { formatChannel, formatInstant } from '../format'
import { ErrorBox } from './ErrorBox'

// Every status the API can return, with the badge colour and the words shown for it.
const statuses: Record<SendStatus, { label: string; className: string }> = {
  Claimed: { label: 'Sending', className: 'badge-warn' },
  Sent: { label: 'Sent', className: 'badge-ok' },
  WillRetry: { label: 'Will retry', className: 'badge-warn' },
  Failed: { label: 'Failed', className: 'badge-error' },
  DryRun: { label: 'Dry run', className: 'badge-info' },
  NoAddress: { label: 'No address', className: 'badge-off' },
}

export function SendsPage() {
  const [state, reload] = useApi(api.listSends)

  return (
    <section>
      <header className="page-header">
        <h1>Sent messages</h1>
        <div className="actions">
          <button type="button" className="secondary" onClick={reload}>
            Refresh
          </button>
        </div>
      </header>
      <p className="muted">
        Every reminder the scheduler has sent or tried to send, newest first (the last 100). Times are in
        your time zone.
      </p>

      {state.status === 'loading' && <p className="muted">Loading sent messages…</p>}
      {state.status === 'error' && <ErrorBox error={state.error} />}
      {state.status === 'ok' && state.data.length === 0 && (
        <p className="empty">Nothing sent yet. The scheduler runs once a minute while the API is running.</p>
      )}
      {state.status === 'ok' && state.data.length > 0 && (
        <table>
          <thead>
            <tr>
              <th>Status</th>
              <th>Item</th>
              <th>Rule</th>
              <th>To</th>
              <th>Message</th>
              <th>Due</th>
              <th>Sent</th>
            </tr>
          </thead>
          <tbody>
            {state.data.map((send) => (
              <tr key={send.id}>
                <td>
                  <span className={`badge ${statuses[send.status]?.className ?? ''}`}>
                    {statuses[send.status]?.label ?? send.status}
                  </span>
                  {send.attempts > 1 && <div className="muted small">{send.attempts} attempts</div>}
                </td>
                <td>{send.itemTitle}</td>
                <td>{send.ruleName}</td>
                <td>
                  {send.recipient ?? <span className="muted">not on file</span>}
                  <div className="muted small">{formatChannel(send.channel)}</div>
                </td>
                <td>
                  <div>{send.subject}</div>
                  <div className="muted small">{send.body}</div>
                  {send.lastError && <div className="error-text small">{send.lastError}</div>}
                </td>
                <td>{formatInstant(send.dueAtUtc)}</td>
                <td>{formatInstant(send.sentUtc)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}
