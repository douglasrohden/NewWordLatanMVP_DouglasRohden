import { useEffect, useRef, useState } from 'react'
import type { KeyboardEvent, PointerEvent } from 'react'
import { axisMoney, formatDate, formatDayMonth, money } from '../format.ts'
import type { ForecastDay, RiskWeek } from '../types.ts'

export type ChartSeries = { name: string; color: string; days: ForecastDay[] }

const TOP = 16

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

// The width on screen, in pixels, of the box the chart is drawn in. The browser reports every change
// (another window size, a phone turned sideways) and the chart is drawn again at the new width.
// That way the text keeps its size on a phone, instead of shrinking together with the drawing.
function useBoxWidth() {
  const box = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(880)

  useEffect(() => {
    const observer = new ResizeObserver(([entry]) => setWidth(Math.max(280, Math.round(entry.contentRect.width))))
    observer.observe(box.current!)
    return () => observer.disconnect()
  }, [])

  return { box, width }
}

// Line chart of the projected balance, day by day. With one series it also marks the lowest point;
// with two (the simulator) it compares them. The same numbers are always available as a table on the page.
export function BalanceChart({ series, riskWeeks }: { series: ChartSeries[]; riskWeeks: RiskWeek[] }) {
  // The day under the cursor (or chosen with the arrow keys), as a position in the list of days.
  const [activeDay, setActiveDay] = useState<number | null>(null)
  const { box, width } = useBoxWidth()

  const days = series[0].days
  const lastDay = days.length - 1
  const single = series.length === 1

  // The drawing uses the pixels of the screen as its coordinates. A narrow chart is a bit shorter
  // and shows fewer dates, so they never run into each other.
  const narrow = width < 640
  const height = narrow ? 270 : 330
  const left = narrow ? 58 : 70 // room for the amounts of the vertical axis
  const right = width - (single ? 66 : 16) // room for the amount written at the end of the line
  const bottom = height - 44 // room for the dates below
  const daysBetweenDates = width < 420 ? 45 : narrow ? 30 : 15

  // The vertical axis always includes zero: below it there is not enough money.
  const balances = series.flatMap((one) => one.days.map((day) => day.balance))
  const lowestBalance = Math.min(0, ...balances)
  const ticks = axisTicks(lowestBalance, Math.max(lowestBalance + 4, 0, ...balances))
  const axisMin = ticks[0]
  const axisMax = ticks[ticks.length - 1]

  const x = (dayIndex: number) => round(left + (dayIndex / lastDay) * (right - left))
  const y = (amount: number) => round(bottom - ((amount - axisMin) / (axisMax - axisMin)) * (bottom - TOP))
  const linePoints = (one: ChartSeries) => one.days.map((day, index) => `${x(index)},${y(day.balance)}`).join(' ')

  const lowestDay = days.reduce((lowest, day, index) => (day.balance < days[lowest].balance ? index : lowest), 0)
  const dayIndexByDate = new Map(days.map((day, index) => [day.date, index]))
  const halfDayWidth = (right - left) / lastDay / 2

  // A date every 15, 30 or 45 days, plus the last day (and none so close to the last one that they would touch).
  const datedDays = days.map((_, index) => index).filter((index) => index % daysBetweenDates === 0 && lastDay - index > daysBetweenDates / 2)
  datedDays.push(lastDay)

  // Used by the mouse and by a finger: a tap or a sideways drag picks the nearest day.
  function handlePointer(event: PointerEvent<SVGSVGElement>) {
    const area = event.currentTarget.getBoundingClientRect()
    const position = ((event.clientX - area.left) / area.width) * width
    const nearestDay = Math.round(((position - left) / (right - left)) * lastDay)
    setActiveDay(Math.min(lastDay, Math.max(0, nearestDay)))
  }

  // The mouse going away hides the day. A finger that lifts leaves it on screen: that is how a tap reads a day.
  function handlePointerLeave(event: PointerEvent<SVGSVGElement>) {
    if (event.pointerType === 'mouse') setActiveDay(null)
  }

  function handleKeyDown(event: KeyboardEvent) {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return
    event.preventDefault() // the arrows must not scroll the page
    const move = event.key === 'ArrowLeft' ? -1 : 1
    setActiveDay((day) => Math.min(lastDay, Math.max(0, (day ?? 0) + move)))
  }

  // Where the box with the numbers of the active day goes. Sideways it slides with the day: at the left edge
  // it hangs to the right of the day, at the right edge to the left, so it never leaves the chart.
  // It sits at the top, or at the bottom when the line is up there and the box would cover it.
  const tooltipShare = activeDay === null ? 0 : round((x(activeDay) / width) * 100)
  const tooltipBelow = activeDay !== null && Math.min(...series.map((one) => y(one.days[activeDay].balance))) < (TOP + bottom) / 2

  const summary = series
    .map((one) => `${one.name}: empieza en ${money(one.days[0].balance)} y termina en ${money(one.days[lastDay].balance)}`)
    .join('. ')

  return (
    <figure className="chart">
      <div
        ref={box}
        className="chart-plot"
        role="img"
        aria-label={`Saldo proyectado para los próximos ${days.length} días. ${summary}.`}
        tabIndex={0}
        onKeyDown={handleKeyDown}
        onFocus={() => setActiveDay((day) => day ?? 0)}
        onBlur={() => setActiveDay(null)}
      >
        <svg viewBox={`0 0 ${width} ${height}`} onPointerDown={handlePointer} onPointerMove={handlePointer} onPointerLeave={handlePointerLeave}>
          {/* Weeks at risk: soft bands behind everything else, with a small gap between neighbours */}
          {riskWeeks.map((week) => {
            const from = x(dayIndexByDate.get(week.from) ?? 0) - halfDayWidth + 1
            const to = x(dayIndexByDate.get(week.to) ?? lastDay) + halfDayWidth - 1
            const start = Math.max(left, from)
            return <rect key={week.from} className="chart-risk" x={round(start)} y={TOP} width={round(Math.min(right, to) - start)} height={bottom - TOP} />
          })}

          {/* Horizontal lines and their amounts; the zero line is stronger */}
          {ticks.map((tick) => (
            <g key={tick}>
              <line className={tick === 0 ? 'chart-zero' : 'chart-grid'} x1={left} x2={right} y1={y(tick)} y2={y(tick)} />
              <text className="chart-tick" x={left - 10} y={y(tick) + 4} textAnchor="end">
                {axisMoney(tick)}
              </text>
            </g>
          ))}

          {datedDays.map((dayIndex) => (
            <text
              key={dayIndex}
              className="chart-tick"
              x={x(dayIndex)}
              y={bottom + 22}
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
              <line className="chart-crosshair" x1={x(activeDay)} x2={x(activeDay)} y1={TOP} y2={bottom} />
              {series.map((one) => (
                <circle key={one.name} className="chart-dot" cx={x(activeDay)} cy={y(one.days[activeDay].balance)} r="4" style={{ fill: one.color }} />
              ))}
            </g>
          ) : null}
        </svg>

        {activeDay !== null ? (
          <div
            className={tooltipBelow ? 'chart-tooltip below' : 'chart-tooltip'}
            style={{ left: `${tooltipShare}%`, transform: `translateX(-${tooltipShare}%)` }}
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
