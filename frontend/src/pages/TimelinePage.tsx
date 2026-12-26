import { useState } from 'react'
import { BalanceChart } from '../components/BalanceChart.tsx'
import { Chip, LoadStatus, PageHeader } from '../components/ui.tsx'
import { formatDate, money, todayIso } from '../format.ts'
import type { Forecast } from '../types.ts'
import { useApi } from '../useApi.ts'

export default function TimelinePage() {
  const { data: forecast, error } = useApi<Forecast>(`/forecast?today=${todayIso()}`)
  const [onlyMovements, setOnlyMovements] = useState(true)

  // Most days have no income and no payment; hiding them leaves the days that explain the changes.
  const days = forecast?.days.filter((day, index) => !onlyMovements || index === 0 || day.income > 0 || day.payments > 0) ?? []

  return (
    <>
      <PageHeader title="Línea de tiempo" lead="Tu saldo proyectado, día por día, durante los próximos 90 días." />
      <LoadStatus error={error} loading={!forecast} />

      {forecast ? (
        <>
          <section className="card">
            <h2>Saldo proyectado</h2>
            <BalanceChart series={[{ name: 'Saldo proyectado', color: 'var(--series-1)', days: forecast.days }]} riskWeeks={forecast.riskWeeks} />
          </section>

          <section className="card">
            <div className="card-heading">
              <h2>Día por día</h2>
              <label className="check">
                <input type="checkbox" checked={onlyMovements} onChange={(event) => setOnlyMovements(event.target.checked)} />
                Solo días con movimientos
              </label>
            </div>
            <div className="table-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Fecha</th>
                    <th className="number">Ingresos</th>
                    <th className="number">Pagos</th>
                    <th className="number">Saldo</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {days.map((day) => (
                    <tr key={day.date}>
                      <td>{formatDate(day.date)}</td>
                      <td className="number">{day.income > 0 ? `+${money(day.income)}` : '—'}</td>
                      <td className="number">{day.payments > 0 ? `−${money(day.payments)}` : '—'}</td>
                      <td className="number strong">{money(day.balance)}</td>
                      <td>{day.balance < 0 ? <Chip kind="critical">⚠ En negativo</Chip> : null}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </>
      ) : null}
    </>
  )
}
