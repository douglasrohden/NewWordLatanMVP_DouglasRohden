import { cloneElement, useId } from 'react'
import type { AriaAttributes, ReactElement, ReactNode } from 'react'

export function PageHeader({ title, lead }: { title: string; lead: string }) {
  return (
    <header className="page-header">
      <h1>{title}</h1>
      <p>{lead}</p>
    </header>
  )
}

// A label, its input and, below, the errors the API reported for that field.
// The input is told where its error is, so a screen reader reads it together with the field.
export function Field({ label, errors, children }: { label: string; errors?: string[]; children: ReactElement<AriaAttributes> }) {
  const errorId = useId()

  return (
    <div className={errors ? 'field invalid' : 'field'}>
      <label>
        <span className="field-label">{label}</span>
        {errors ? cloneElement(children, { 'aria-invalid': true, 'aria-describedby': errorId }) : children}
      </label>
      {errors ? (
        <span id={errorId} className="field-error" role="alert">
          {errors.join(' ')}
        </span>
      ) : null}
    </div>
  )
}

// A message box. "error" and "warning" carry an icon, so the meaning never depends on color alone.
export function Note({ kind = 'info', children }: { kind?: 'info' | 'error' | 'warning' | 'success'; children: ReactNode }) {
  const icon = { info: null, error: '⚠', warning: '⚠', success: '✓' }[kind]

  return (
    <div className={`note ${kind}`} role={{ info: undefined, error: 'alert', warning: 'alert', success: 'status' }[kind]}>
      {icon ? (
        <span className="note-icon" aria-hidden="true">
          {icon}
        </span>
      ) : null}
      <div>{children}</div>
    </div>
  )
}

// What a page shows while its data is loading, or when loading failed.
export function LoadStatus({ error, loading }: { error?: string; loading: boolean }) {
  if (error) return <Note kind="error">{error}</Note>
  return loading ? <p className="muted">Cargando…</p> : null
}

// A small label next to a value, such as "Vencida" or "Pagada".
export function Chip({ kind, children }: { kind: 'critical' | 'good' | 'neutral'; children: ReactNode }) {
  return <span className={`chip ${kind}`}>{children}</span>
}
