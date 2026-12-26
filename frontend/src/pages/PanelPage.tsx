import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { Link } from 'react-router'
import { api, ApiError, errorMessage, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { BalanceChart } from '../components/BalanceChart.tsx'
import { RiskList } from '../components/RiskList.tsx'
import { Chip, Field, LoadStatus, Note, PageHeader } from '../components/ui.tsx'
import { formatDate, money, numberOrNull, todayIso } from '../format.ts'
import type { Forecast, UpcomingPayment } from '../types.ts'
import { useApi } from '../useApi.ts'

export default function PanelPage() {
  const today = todayIso()
  const { data: forecast, error, reload } = useApi<Forecast>(`/forecast?today=${today}`)
  const [payError, setPayError] = useState<string>()
  // While one payment is being saved, no other can be pressed: they all take money from the same balance.
  const [busy, setBusy] = useState(false)

  async function pay(payment: UpcomingPayment) {
    const question = `¿Marcar como pagada la cuota ${payment.number} de "${payment.description}"? Se descontarán ${money(payment.amount)} de tu saldo.`
    if (!window.confirm(question)) return

    setBusy(true)
    try {
      await api.post(`/payment-commitments/${payment.commitmentId}/installments/${payment.number}/pay`)
      setPayError(undefined)
    } catch (problem) {
      setPayError(errorMessage(problem))
    } finally {
      setBusy(false)
    }
    reload()
  }

  return (
    <>
      <PageHeader title="Panel" lead="Tus próximos 90 días de un vistazo." />
      <LoadStatus error={error} loading={!forecast} />

      {forecast ? (
        <>
          <section className="card hero">
            <div>
              <p className="eyebrow">Monto seguro de hoy</p>
              <p className="hero-figure">{money(forecast.safeToSpendToday)}</p>
              <p className="muted">
                Es lo máximo que puedes gastar hoy sin que tu saldo quede bajo cero en algún momento de los próximos 90 días.
              </p>
              {forecast.safeToSpendToday === 0 && forecast.riskWeeks.length > 0 ? (
                <p className="hero-warning">⚠ Hoy no hay margen: con lo registrado, algún día el saldo queda en negativo. Mira las alertas.</p>
              ) : null}
            </div>
            {/* The key resets the form if the balance changes meanwhile, for example after paying an installment */}
            <BalanceEditor key={forecast.currentBalance} balance={forecast.currentBalance} onReload={reload} />
          </section>

          <section className="tiles" aria-label="Saldo proyectado">
            {/* Today counts as the first day, so "30 días" ends on the day in position 29 */}
            <StatTile label="Saldo proyectado a 30 días" until={forecast.days[29].date} value={forecast.balanceIn30Days} today={forecast.currentBalance} />
            <StatTile label="Saldo proyectado a 60 días" until={forecast.days[59].date} value={forecast.balanceIn60Days} today={forecast.currentBalance} />
            <StatTile label="Saldo proyectado a 90 días" until={forecast.days[89].date} value={forecast.balanceIn90Days} today={forecast.currentBalance} />
          </section>

          {/* On a wide screen these two share a row: the chart at the left and the alerts beside it (index.css, .split) */}
          <div className="split">
            <section className="card">
              <h2>Alertas de riesgo</h2>
              <RiskList weeks={forecast.riskWeeks} />
            </section>

            <section className="card">
              <h2>Saldo proyectado día a día</h2>
              <BalanceChart series={[{ name: 'Saldo proyectado', color: 'var(--series-1)', days: forecast.days }]} riskWeeks={forecast.riskWeeks} />
              <p>
                <Link to="/linea-de-tiempo">Ver la tabla con los 90 días</Link>
              </p>
            </section>
          </div>

          <section className="card">
            <h2>Próximos pagos</h2>
            <p className="muted">
              Cuotas pendientes hasta el {formatDate(forecast.days[29].date)} (30 días contando hoy) y las que ya vencieron.
            </p>
            {payError ? <Note kind="error">{payError}</Note> : null}
            {forecast.upcomingPayments.length === 0 ? (
              <p className="empty">No tienes pagos pendientes en los próximos 30 días.</p>
            ) : (
              <div className="table-scroll">
                {/* "stack": on a phone each row is drawn as a small block (index.css) */}
                <table className="stack">
                  <thead>
                    <tr>
                      <th>Vence</th>
                      <th>Pago</th>
                      <th className="number">Monto</th>
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    {forecast.upcomingPayments.map((payment) => (
                      <tr key={`${payment.commitmentId}-${payment.number}`}>
                        <td data-label="Vence">
                          {formatDate(payment.dueDate)} {payment.dueDate < today ? <Chip kind="critical">⚠ Vencida</Chip> : null}
                        </td>
                        <td className="row-title">
                          {payment.description}
                          <span className="muted">
                            {' '}
                            · cuota {payment.number} de {payment.installmentCount}
                          </span>
                        </td>
                        <td className="number row-amount">{money(payment.amount)}</td>
                        <td className="actions">
                          <button type="button" className="button secondary small" disabled={busy} onClick={() => pay(payment)}>
                            Marcar como pagada
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      ) : null}
    </>
  )
}

function StatTile({ label, until, value, today }: { label: string; until: string; value: number; today: number }) {
  const change = value - today

  return (
    <div className="card tile">
      <p className="tile-label">{label}</p>
      <p className="tile-date muted">al {formatDate(until)}</p>
      <p className="tile-value">{money(value)}</p>
      <p className="tile-change muted">
        {change === 0 ? (
          'Igual que hoy'
        ) : (
          <>
            {/* The arrow has a color; "más" or "menos" says the same in words */}
            <span className={change > 0 ? 'trend up' : 'trend down'} aria-hidden="true">
              {change > 0 ? '↑' : '↓'}
            </span>{' '}
            {money(Math.abs(change))} {change > 0 ? 'más' : 'menos'} que hoy
          </>
        )}
      </p>
      {value < 0 ? <Chip kind="critical">⚠ En negativo</Chip> : null}
    </div>
  )
}

// The balance is the starting point of every calculation, so the user can correct it at any time.
function BalanceEditor({ balance, onReload }: { balance: number; onReload: () => void }) {
  const [editing, setEditing] = useState(false)
  const [text, setText] = useState('')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [conflict, setConflict] = useState(false)
  const [saving, setSaving] = useState(false)

  function closeAndReload() {
    setEditing(false)
    onReload()
  }

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    if (conflict) return
    setSaving(true)
    try {
      await api.put('/me/balance', { currentBalance: numberOrNull(text), previousBalance: balance })
      closeAndReload()
    } catch (error) {
      setConflict(error instanceof ApiError && error.status === 409)
      setErrors(toFormErrors(error))
    } finally {
      setSaving(false)
    }
  }

  if (!editing) {
    return (
      <div className="balance">
        <p className="eyebrow">Saldo actual</p>
        <p className="balance-figure">{money(balance)}</p>
        <button
          type="button"
          className="button secondary small"
          onClick={() => {
            setText(String(balance))
            setErrors(noErrors)
            setConflict(false)
            setEditing(true)
          }}
        >
          Actualizar saldo
        </button>
      </div>
    )
  }

  return (
    <form className="balance" onSubmit={handleSubmit} noValidate>
      <Field label="Saldo actual" errors={errors.fields.currentBalance}>
        <input type="number" step="0.01" value={text} onChange={(event) => setText(event.target.value)} autoFocus />
      </Field>
      <p className="muted">No sumes los ingresos con fecha de hoy: la proyección ya los cuenta.</p>
      {errors.message && !errors.fields.currentBalance ? <Note kind="error">{errors.message}</Note> : null}
      <div className="button-row">
        {conflict ? (
          <button type="button" className="button small" onClick={closeAndReload}>
            Cargar el saldo actual
          </button>
        ) : (
          <button className="button small" disabled={saving}>
            Guardar
          </button>
        )}
        <button type="button" className="button secondary small" onClick={() => setEditing(false)}>
          Cancelar
        </button>
      </div>
    </form>
  )
}
