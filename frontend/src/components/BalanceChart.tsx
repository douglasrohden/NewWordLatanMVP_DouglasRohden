import { useState } from 'react'
import type { KeyboardEvent, PointerEvent } from 'react'
import { axisMoney, formatDate, formatDayMonth, money } from '../format.ts'
import type { ForecastDay, RiskWeek } from '../types.ts'

export type ChartSeries = { name: string; color: string; days: ForecastDay[] }

// The chart is drawn in a fixed coordinate space and the SVG scales it to the width available.
const WIDTH = 880
const HEIGHT = 330
const LEFT = 70 // room for the amounts of the vertical axis
const RIGHT = 780 // room for the amount written at the end of the line
const TOP = 16
const BOTTOM = 286 // room for the dates below

const round = (value: number) => Math.round(value * 10) / 10

// Round amounts for the vertical axis: steps of 1, 2 or 5 times a power of ten, covering from min to max.
function axisTicks(min: number, max: number) {
  const roughStep = (max - min) / 5
  const magnitude = 10 ** Math.floor(Math.log10(roughStep))
  const step = [1, 2, 5, 10].map((factor) => factor * magnitude).find((candidate) => candidate >= roughStep)!

  const ticks = [Math.floor(min / step) * step]
  while (ticks[ticks.length - 1] < max) ticks.push(ticks[ticks.length - 1] + step)
  return ticks
}

// Line chart of the projected balance, day by day. With one series it also marks the lowest point;
// with two (the simulator) it compares them. The same numbers are always available as a table on the page.
export function BalanceChart({ series, riskWeeks }: { series: ChartSeries[]; riskWeeks: RiskWeek[] }) {
  // The day under the cursor (or chosen with the arrow keys), as a position in the list of days.
  const [activeDay, setActiveDay] = useState<number | null>(null)

  const days = series[0].days
  const lastDay = days.length - 1
  const single = series.length === 1

  // The vertical axis always includes zero: below it there is not enough money.
  const balances = series.flatMap((one) => one.days.map((day) => day.balance))
  const lowestBalance = Math.min(0, ...balances)
  const ticks = axisTicks(lowestBalance, Math.max(lowestBalance + 4, 0, ...balances))
  const axisMin = ticks[0]
  const axisMax = ticks[ticks.length - 1]

  const x = (dayIndex: number) => round(LEFT + (dayIndex / lastDay) * (RIGHT - LEFT))
  const y = (amount: number) => round(BOTTOM - ((amount - axisMin) / (axisMax - axisMin)) * (BOTTOM - TOP))
  const linePoints = (one: ChartSeries) => one.days.map((day, index) => `${x(index)},${y(day.balance)}`).join(' ')

  const lowestDay = days.reduce((lowest, day, index) => (day.balance < days[lowest].balance ? index : lowest), 0)
  const dayIndexByDate = new Map(days.map((day, index) => [day.date, index]))
  const halfDayWidth = (RIGHT - LEFT) / lastDay / 2

  function handlePointerMove(event: PointerEvent<SVGSVGElement>) {
    const box = event.currentTarget.getBoundingClientRect()
    const position = ((event.clientX - box.left) / box.width) * WIDTH
    const nearestDay = Math.round(((position - LEFT) / (RIGHT - LEFT)) * lastDay)
    setActiveDay(Math.min(lastDay, Math.max(0, nearestDay)))
  }

  function handleKeyDown(event: KeyboardEvent) {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return
    event.preventDefault() // the arrows must not scroll the page
    const move = event.key === 'ArrowLeft' ? -1 : 1
    setActiveDay((day) => Math.min(lastDay, Math.max(0, (day ?? 0) + move)))
  }

  const summary = series
    .map((one) => `${one.name}: empieza en ${money(one.days[0].balance)} y termina en ${money(one.days[lastDay].balance)}`)
    .join('. ')

  return (
    <figure className="chart">
      <div className="chart-scroll">
        <div
          className="chart-plot"
          role="img"
          aria-label={`Saldo proyectado para los próximos ${days.length} días. ${summary}.`}
          tabIndex={0}
          onKeyDown={handleKeyDown}
          onFocus={() => setActiveDay((day) => day ?? 0)}
          onBlur={() => setActiveDay(null)}
        >
          <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} onPointerMove={handlePointerMove} onPointerLeave={() => setActiveDay(null)}>
            {/* Weeks at risk: soft bands behind everything else, with a small gap between neighbours */}
            {riskWeeks.map((week) => {
              const from = x(dayIndexByDate.get(week.from) ?? 0) - halfDayWidth + 1
              const to = x(dayIndexByDate.get(week.to) ?? lastDay) + halfDayWidth - 1
              const left = Math.max(LEFT, from)
              return <rect key={week.from} className="chart-risk" x={round(left)} y={TOP} width={round(Math.min(RIGHT, to) - left)} height={BOTTOM - TOP} />
            })}

            {/* Horizontal lines and their amounts; the zero line is stronger */}
            {ticks.map((tick) => (
              <g key={tick}>
                <line className={tick === 0 ? 'chart-zero' : 'chart-grid'} x1={LEFT} x2={RIGHT} y1={y(tick)} y2={y(tick)} />
                <text className="chart-tick" x={LEFT - 10} y={y(tick) + 4} textAnchor="end">
                  {axisMoney(tick)}
                </text>
              </g>
            ))}

            {/* A date every 15 days, plus the last day */}
            {[0, 15, 30, 45, 60, 75, lastDay].map((dayIndex) => (
              <text
                key={dayIndex}
                className="chart-tick"
                x={x(dayIndex)}
                y={BOTTOM + 22}
                textAnchor={dayIndex === 0 ? 'start' : dayIndex === lastDay ? 'end' : 'middle'}
              >
                {formatDayMonth(days[dayIndex].date)}
              </text>
            ))}

            {single ? (
              <polygon
                className="chart-area"
                points={`${linePoints(series[0])} ${x(lastDay)},${y(0)} ${x(0)},${y(0)}`}
                style={{ fill: series[0].color }}
              />
            ) : null}

            {series.map((one) => (
              <g key={one.name}>
                <polyline className="chart-line" points={linePoints(one)} style={{ stroke: one.color }} />
                <circle className="chart-dot" cx={x(lastDay)} cy={y(one.days[lastDay].balance)} r="4" style={{ fill: one.color }} />
              </g>
            ))}

            {single ? (
              <>
                <circle className="chart-dot" cx={x(lowestDay)} cy={y(days[lowestDay].balance)} r="4" style={{ fill: series[0].color }} />
                <text className="chart-end-label" x={x(lastDay) + 10} y={y(days[lastDay].balance) + 4}>
                  {axisMoney(days[lastDay].balance)}
                </text>
              </>
            ) : null}

            {activeDay !== null ? (
              <g>
                <line className="chart-crosshair" x1={x(activeDay)} x2={x(activeDay)} y1={TOP} y2={BOTTOM} />
                {series.map((one) => (
                  <circle key={one.name} className="chart-dot" cx={x(activeDay)} cy={y(one.days[activeDay].balance)} r="4" style={{ fill: one.color }} />
                ))}
              </g>
            ) : null}
          </svg>

          {activeDay !== null ? (
            <div
              className={activeDay > lastDay / 2 ? 'chart-tooltip before' : 'chart-tooltip after'}
              style={{ left: `${round((x(activeDay) / WIDTH) * 100)}%` }}
            >
              <p className="chart-tooltip-date">{formatDate(days[activeDay].date)}</p>
              {series.map((one) => (
                <p key={one.name}>
                  <span className="line-key" style={{ background: one.color }} />
                  <strong>{money(one.days[activeDay].balance)}</strong> {one.name}
                </p>
              ))}
              {single && days[activeDay].income > 0 ? <p className="muted">Ingresos: +{money(days[activeDay].income)}</p> : null}
              {single && days[activeDay].payments > 0 ? <p className="muted">Pagos: −{money(days[activeDay].payments)}</p> : null}
            </div>
          ) : null}
        </div>
      </div>

      <figcaption className="chart-legend">
        {single ? (
          <span>
            <span className="dot-key" style={{ background: series[0].color }} />
            Punto más bajo: {money(days[lowestDay].balance)} el {formatDate(days[lowestDay].date)}
          </span>
        ) : (
          series.map((one) => (
            <span key={one.name}>
              <span className="line-key" style={{ background: one.color }} />
              {one.name}
            </span>
          ))
        )}
        {riskWeeks.length > 0 ? (
          <span>
            <span className="band-key" />
            <span aria-hidden="true">⚠ </span>
            Semana en riesgo: algún día con saldo bajo cero
          </span>
        ) : null}
        <span className="chart-hint">Pasa el cursor o usa las flechas ← → para ver cada día.</span>
      </figcaption>
    </figure>
  )
}
