import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, errorMessage, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { Field, LoadStatus, Note, PageHeader } from '../components/ui.tsx'
import { formatDate, money, numberOrNull, todayIso } from '../format.ts'
import { recurrenceLabels } from '../types.ts'
import type { Category, Income, Recurrence } from '../types.ts'
import { useApi } from '../useApi.ts'

export default function IncomesPage() {
  const incomes = useApi<Income[]>('/incomes')
  const categories = useApi<Category[]>('/categories')
  const [editing, setEditing] = useState<Income | null>(null)
  // Goes up after every save: a new key makes React build the form again, empty.
  const [saves, setSaves] = useState(0)
  const [deleteError, setDeleteError] = useState<string>()
  const [busy, setBusy] = useState(false)

  async function remove(income: Income) {
    if (!window.confirm(`¿Eliminar el ingreso "${income.description}"?`)) return

    setBusy(true)
    try {
      await api.delete(`/incomes/${income.id}`)
      setDeleteError(undefined)
      if (editing?.id === income.id) setEditing(null)
    } catch (problem) {
      setDeleteError(errorMessage(problem))
    } finally {
      setBusy(false)
    }
    incomes.reload()
  }

  return (
    <>
      <PageHeader title="Ingresos" lead="El dinero que esperas recibir: sueldo, trabajos, cobros." />
      <LoadStatus error={incomes.error ?? categories.error} loading={!incomes.data || !categories.data} />

      {incomes.data && categories.data ? (
        <>
          {/* The key gives the form a fresh state every time another income is chosen */}
          <IncomeForm
            key={`${editing?.id ?? 'new'}-${saves}`}
            income={editing}
            categories={categories.data.filter((category) => category.type === 'Ingreso')}
            onSaved={() => {
              setEditing(null)
              setSaves((count) => count + 1)
              incomes.reload()
            }}
            onCancel={() => setEditing(null)}
          />

          <section className="card">
            <h2>Tus ingresos</h2>
            {deleteError ? <Note kind="error">{deleteError}</Note> : null}
            {incomes.data.length === 0 ? (
              <p className="empty">Todavía no registraste ingresos.</p>
            ) : (
              <div className="table-scroll">
                <table className="stack">
                  <thead>
                    <tr>
                      <th>Descripción</th>
                      <th className="secondary">Categoría</th>
                      <th className="secondary">Fecha</th>
                      <th className="secondary">Se repite</th>
                      <th className="number">Monto</th>
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    {incomes.data.map((income) => (
                      <tr key={income.id}>
                        <td className="row-title">
                          {income.description}
                          {/* Where the secondary columns do not fit they are hidden, and this line replaces them */}
                          <span className="narrow-only muted">
                            {income.categoryName ?? 'Sin categoría'} · {formatDate(income.date)} · {recurrenceLabels[income.recurrence]}
                          </span>
                        </td>
                        <td className="secondary">{income.categoryName ?? <span className="muted">Sin categoría</span>}</td>
                        <td className="secondary">{formatDate(income.date)}</td>
                        <td className="secondary">{recurrenceLabels[income.recurrence]}</td>
                        <td className="number row-amount">{money(income.amount)}</td>
                        <td className="actions">
                          <button type="button" className="button secondary small" onClick={() => setEditing(income)}>
                            Editar
                          </button>
                          <button type="button" className="button quiet small" disabled={busy} onClick={() => remove(income)}>
                            Eliminar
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

type IncomeFormProps = { income: Income | null; categories: Category[]; onSaved: () => void; onCancel: () => void }

function IncomeForm({ income, categories, onSaved, onCancel }: IncomeFormProps) {
  const [description, setDescription] = useState(income?.description ?? '')
  const [categoryId, setCategoryId] = useState(income?.categoryId ? String(income.categoryId) : '')
  const [amount, setAmount] = useState(income ? String(income.amount) : '')
  const [date, setDate] = useState(income?.date ?? todayIso())
  const [recurrence, setRecurrence] = useState<Recurrence>(income?.recurrence ?? 'Mensual')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [saving, setSaving] = useState(false)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    const body = { description, categoryId: numberOrNull(categoryId), amount: numberOrNull(amount), date: date || null, recurrence }

    setSaving(true)
    try {
      if (income) await api.put(`/incomes/${income.id}`, body)
      else await api.post('/incomes', body)
      onSaved()
    } catch (error) {
      setErrors(toFormErrors(error))
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="card form" onSubmit={handleSubmit} noValidate>
      <h2>{income ? 'Editar ingreso' : 'Nuevo ingreso'}</h2>
      <div className="form-grid">
        <Field label="Descripción" errors={errors.fields.description}>
          <input value={description} onChange={(event) => setDescription(event.target.value)} placeholder="Por ejemplo: sueldo" />
        </Field>
        <Field label="Categoría (opcional)" errors={errors.fields.categoryId}>
          <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
            <option value="">Sin categoría</option>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Monto" errors={errors.fields.amount}>
          <input type="number" step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} />
        </Field>
        <Field label={recurrence === 'Unica' ? 'Fecha' : 'Fecha del primer ingreso'} errors={errors.fields.date}>
          <input type="date" value={date} onChange={(event) => setDate(event.target.value)} />
        </Field>
        <Field label="Se repite" errors={errors.fields.recurrence}>
          <select value={recurrence} onChange={(event) => setRecurrence(event.target.value as Recurrence)}>
            {Object.entries(recurrenceLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {errors.message ? <Note kind="error">{errors.message}</Note> : null}
      <div className="button-row">
        <button className="button" disabled={saving}>
          {income ? 'Guardar cambios' : 'Agregar ingreso'}
        </button>
        {income ? (
          <button type="button" className="button secondary" onClick={onCancel}>
            Cancelar
          </button>
        ) : null}
      </div>
    </form>
  )
}
