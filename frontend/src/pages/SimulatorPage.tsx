import { useRef, useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { BalanceChart } from '../components/BalanceChart.tsx'
import { RiskList } from '../components/RiskList.tsx'
import { Field, Note, PageHeader } from '../components/ui.tsx'
import { money, numberOrNull, todayIso } from '../format.ts'
import type { Simulation } from '../types.ts'

export default function SimulatorPage() {
  const today = todayIso()
  const [withPurchase, setWithPurchase] = useState(true)
  const [totalAmount, setTotalAmount] = useState('')
  const [installmentCount, setInstallmentCount] = useState('6')
  const [firstDueDate, setFirstDueDate] = useState(today)
  const [withLowerIncome, setWithLowerIncome] = useState(false)
  const [reduction, setReduction] = useState('20')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [result, setResult] = useState<Simulation>()
  const revision = useRef(0)

  // Editing the scenario also invalidates any answer still on its way.
  function clearSimulation() {
    revision.current++
    setResult(undefined)
    setErrors(noErrors)
  }

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    clearSimulation()
    const submitted = revision.current

    // An empty percentage would be read as "no reduction", so it is stopped here.
    if (withLowerIncome && reduction.trim() === '') {
      setErrors({ fields: { incomeReductionPercent: ['Escribe un porcentaje entre 0 y 100.'] }, message: 'Revisa los campos marcados.' })
      return
    }

    try {
      const simulation = await api.post<Simulation>('/forecast/simulate', {
        today,
        purchase: withPurchase
          ? { totalAmount: numberOrNull(totalAmount), installmentCount: numberOrNull(installmentCount), firstDueDate: firstDueDate || null }
          : null,
        incomeReductionPercent: withLowerIncome ? numberOrNull(reduction) : null,
      })
      if (submitted === revision.current) setResult(simulation)
    } catch (error) {
      if (submitted === revision.current) setErrors(toFormErrors(error))
    }
  }

  return (
    <>
      <PageHeader title="Simulador" lead="Prueba una decisión y mira su efecto antes de tomarla. Nada de lo que simules se guarda." />

      <form className="card form" onSubmit={handleSubmit} onChange={clearSimulation} noValidate>
        <h2>¿Qué quieres probar?</h2>

        <label className="check">
          <input type="checkbox" checked={withPurchase} onChange={(event) => setWithPurchase(event.target.checked)} />
          Comprar algo en cuotas
        </label>
        {withPurchase ? (
          <div className="form-grid">
            <Field label="Monto total de la compra" errors={errors.fields['purchase.totalAmount']}>
              <input type="number" step="0.01" value={totalAmount} onChange={(event) => setTotalAmount(event.target.value)} />
            </Field>
            <Field label="Número de cuotas" errors={errors.fields['purchase.installmentCount']}>
              <input type="number" step="1" min="1" max="60" value={installmentCount} onChange={(event) => setInstallmentCount(event.target.value)} />
            </Field>
            <Field label="Fecha de la primera cuota" errors={errors.fields['purchase.firstDueDate']}>
              <input type="date" value={firstDueDate} onChange={(event) => setFirstDueDate(event.target.value)} />
            </Field>
          </div>
        ) : null}

        <label className="check">
          <input type="checkbox" checked={withLowerIncome} onChange={(event) => setWithLowerIncome(event.target.checked)} />
          Ganar menos durante los próximos 30 días
        </label>
        {withLowerIncome ? (
          <div className="form-grid">
            <Field label="¿Cuánto menos? (porcentaje)" errors={errors.fields.incomeReductionPercent}>
              <input type="number" step="1" min="0" max="100" value={reduction} onChange={(event) => setReduction(event.target.value)} />
            </Field>
          </div>
        ) : null}

        {errors.fields.purchase ? <Note kind="error">{errors.fields.purchase.join(' ')}</Note> : null}
        {errors.message && !errors.fields.purchase ? <Note kind="error">{errors.message}</Note> : null}
        <div className="button-row">
          <button className="button">Simular</button>
        </div>
      </form>

      {result ? <SimulationResult result={result} /> : null}
    </>
  )
}

function SimulationResult({ result }: { result: Simulation }) {
  const { current, simulated } = result
  const newRiskWeeks = simulated.riskWeeks.length - current.riskWeeks.length
  const weeksDifference = newRiskWeeks === 0 ? '—' : `${newRiskWeeks > 0 ? '+' : '−'}${Math.abs(newRiskWeeks)}`

  const rows = [
    { label: 'Monto seguro de hoy', now: current.safeToSpendToday, then: simulated.safeToSpendToday },
    { label: 'Saldo a 30 días', now: current.balanceIn30Days, then: simulated.balanceIn30Days },
    { label: 'Saldo a 60 días', now: current.balanceIn60Days, then: simulated.balanceIn60Days },
    { label: 'Saldo a 90 días', now: current.balanceIn90Days, then: simulated.balanceIn90Days },
  ]

  return (
    <>
      <section className="card">
        <h2>Resultado</h2>
        {simulated.riskWeeks.length === 0 ? (
          <Note kind="success">Puedes hacerlo: ningún día de los próximos 90 queda con saldo bajo cero.</Note>
        ) : newRiskWeeks > 0 ? (
          <Note kind="warning">
            Cuidado: con este cambio {newRiskWeeks === 1 ? 'aparece 1 semana en riesgo nueva' : `aparecen ${newRiskWeeks} semanas en riesgo nuevas`}.
          </Note>
        ) : (
          <Note>No aparecen semanas en riesgo nuevas, pero las que ya tenías siguen ahí.</Note>
        )}

        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th />
                <th className="number">Plan actual</th>
                <th className="number">Con la simulación</th>
                <th className="number phone-hidden">Diferencia</th>
              </tr>
            </thead>
            <tbody>
              {/* A phone has no room for the last column: there it is hidden and the difference goes under the simulated amount */}
              {rows.map((row) => {
                const difference = row.then === row.now ? '—' : `${row.then > row.now ? '+' : ''}${money(row.then - row.now)}`
                return (
                  <tr key={row.label}>
                    <td>{row.label}</td>
                    <td className="number">{money(row.now)}</td>
                    <td className="number strong">
                      {money(row.then)}
                      <span className="phone-only muted">{difference}</span>
                    </td>
                    <td className="number phone-hidden">{difference}</td>
                  </tr>
                )
              })}
              <tr>
                <td>Semanas en riesgo</td>
                <td className="number">{current.riskWeeks.length}</td>
                <td className="number strong">
                  {simulated.riskWeeks.length}
                  <span className="phone-only muted">{weeksDifference}</span>
                </td>
                <td className="number phone-hidden">{weeksDifference}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      {/* As on the panel: on a wide screen the chart takes the left and the weeks at risk go beside it */}
      <div className="split">
        <section className="card">
          <h2>Semanas en riesgo con la simulación</h2>
          <RiskList weeks={simulated.riskWeeks} />
        </section>

        <section className="card">
          <h2>Saldo proyectado: plan actual y simulación</h2>
          <BalanceChart
            series={[
              { name: 'Plan actual', color: 'var(--series-1)', days: current.days },
              { name: 'Con la simulación', color: 'var(--series-2)', days: simulated.days },
            ]}
            riskWeeks={simulated.riskWeeks}
          />
        </section>
      </div>
    </>
  )
}
