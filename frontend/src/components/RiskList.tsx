import { formatDayMonth, money } from '../format.ts'
import type { RiskWeek } from '../types.ts'
import { Note } from './ui.tsx'

// The weeks in which the projected balance goes below zero.
export function RiskList({ weeks }: { weeks: RiskWeek[] }) {
  if (weeks.length === 0) return <Note kind="success">No hay semanas en riesgo en los próximos 90 días.</Note>

  return (
    <ul className="risk-list">
      {weeks.map((week) => (
        <li key={week.from}>
          <span className="risk-icon" aria-hidden="true">
            ⚠
          </span>
          <div>
            <strong>
              Semana del {formatDayMonth(week.from)} al {formatDayMonth(week.to)}
            </strong>
            <p>
              El saldo queda en negativo desde el {formatDayMonth(week.firstNegativeDay)} y baja hasta{' '}
              {money(week.lowestBalance)}.
            </p>
          </div>
        </li>
      ))}
    </ul>
  )
}
