import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, ApiError, errorMessage, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { Field, LoadStatus, Note, PageHeader } from '../components/ui.tsx'
import { formatDate, money, numberOrNull, todayIso } from '../format.ts'
import { priorityLabels } from '../types.ts'
import type { Category, Page, Payment, PaymentListItem, Priority } from '../types.ts'
import { useApi } from '../useApi.ts'
import { PaymentEditor } from './PaymentEditor.tsx'

const PAGE_SIZE = 10

type SortBy = 'firstDueDate' | 'description' | 'totalAmount' | 'category' | 'priority'

// Everything the list asks the server for. Changing any of it loads the list again.
type ListQuery = { page: number; search: string; categoryId: string; priority: string; sortBy: SortBy; sortDir: 'asc' | 'desc' }

const firstQuery: ListQuery = { page: 1, search: '', categoryId: '', priority: '', sortBy: 'firstDueDate', sortDir: 'asc' }

export default function PaymentsPage() {
  const categories = useApi<Category[]>('/categories')
  const [query, setQuery] = useState(firstQuery)
  const [searchText, setSearchText] = useState('')
  // 'new' shows the form to create a payment; a number opens that payment.
  const [open, setOpen] = useState<number | 'new' | null>(null)
  const [deleteError, setDeleteError] = useState<string>()
  const [busy, setBusy] = useState(false)

  // The server does the paging, the filtering and the sorting; the page only describes what it wants.
  const params = new URLSearchParams({ page: String(query.page), pageSize: String(PAGE_SIZE), sortBy: query.sortBy, sortDir: query.sortDir })
  if (query.search) params.set('search', query.search)
  if (query.categoryId) params.set('categoryId', query.categoryId)
  if (query.priority) params.set('priority', query.priority)
  const payments = useApi<Page<PaymentListItem>>(`/payment-commitments?${params}`)

  const paymentCategories = categories.data?.filter((category) => category.type === 'Pago') ?? []
  const pageCount = payments.data ? Math.max(1, Math.ceil(payments.data.total / PAGE_SIZE)) : 1
  const filtered = query.search !== '' || query.categoryId !== '' || query.priority !== ''

  // A new filter or a new order always goes back to the first page.
  const change = (changes: Partial<ListQuery>) => setQuery((current) => ({ ...current, page: 1, ...changes }))

  // Deleting or editing can empty the last page: then the list moves back to the new last one.
  if (payments.data && payments.data.page === query.page && query.page > pageCount) change({ page: pageCount })

  const sortBy = (column: SortBy) =>
    change({ sortBy: column, sortDir: query.sortBy === column && query.sortDir === 'asc' ? 'desc' : 'asc' })

  function handleSearch(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    change({ search: searchText.trim() })
  }

  function clearFilters() {
    setSearchText('')
    change({ search: '', categoryId: '', priority: '' })
  }

  async function remove(payment: PaymentListItem) {
    if (!window.confirm(`¿Eliminar el pago "${payment.description}" con todas sus cuotas?`)) return

    setBusy(true)
    try {
      // The version says which copy the user was looking at. If it changed since then, the API answers 409.
      await api.delete(`/payment-commitments/${payment.id}?version=${payment.version}`)
      setDeleteError(undefined)
      if (open === payment.id) setOpen(null)
    } catch (problem) {
      setDeleteError(
        problem instanceof ApiError && problem.status === 409
          ? 'El pago cambió antes de que lo eliminaras, así que no se borró. La lista ya está actualizada: revísalo y, si todavía quieres borrarlo, pulsa Eliminar otra vez.'
          : errorMessage(problem),
      )
    } finally {
      setBusy(false)
    }
    payments.reload()
  }

  return (
    <>
      <PageHeader title="Pagos" lead="Lo que tienes que pagar: gastos fijos, cuotas, suscripciones y pagos únicos." />
      <LoadStatus error={payments.error ?? categories.error} loading={!payments.data || !categories.data} />

      {open === 'new' ? (
        <NewPaymentForm
          categories={paymentCategories}
          onCreated={(payment) => {
            payments.reload()
            setOpen(payment.id) // shows the installments that were just created
          }}
          onCancel={() => setOpen(null)}
        />
      ) : null}

      {typeof open === 'number' ? (
        <PaymentEditor key={open} id={open} categories={paymentCategories} onChanged={payments.reload} onClose={() => setOpen(null)} />
      ) : null}

      {payments.data && categories.data ? (
        <section className="card">
          <div className="card-heading">
            <h2>Tus pagos</h2>
            <button type="button" className="button" onClick={() => setOpen('new')}>
              Nuevo pago
            </button>
          </div>

          <form className="filters" onSubmit={handleSearch}>
            <Field label="Buscar por descripción">
              <input type="search" maxLength={120} value={searchText} onChange={(event) => setSearchText(event.target.value)} />
            </Field>
            <button className="button secondary">Buscar</button>
            <Field label="Categoría">
              <select value={query.categoryId} onChange={(event) => change({ categoryId: event.target.value })}>
                <option value="">Todas</option>
                {paymentCategories.map((category) => (
                  <option key={category.id} value={category.id}>
                    {category.name}
                  </option>
                ))}
              </select>
            </Field>
            <Field label="Prioridad">
              <select value={query.priority} onChange={(event) => change({ priority: event.target.value })}>
                <option value="">Todas</option>
                {Object.entries(priorityLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </Field>
            {filtered ? (
              <button type="button" className="button quiet" onClick={clearFilters}>
                Quitar filtros
              </button>
            ) : null}
          </form>

          {deleteError ? <Note kind="error">{deleteError}</Note> : null}

          {payments.data.total === 0 ? (
            <p className="empty">{filtered ? 'Ningún pago coincide con los filtros.' : 'Todavía no registraste pagos.'}</p>
          ) : (
            <>
              <div className="table-scroll">
                <table className="stack sortable">
                  <thead>
                    <tr>
                      <SortHeader label="Descripción" column="description" query={query} onSort={sortBy} />
                      <SortHeader label="Categoría" column="category" query={query} onSort={sortBy} secondary />
                      <SortHeader label="1.ª cuota" column="firstDueDate" query={query} onSort={sortBy} secondary />
                      <th className="secondary">Pagadas</th>
                      <SortHeader label="Prioridad" column="priority" query={query} onSort={sortBy} secondary />
                      <SortHeader label="Total" column="totalAmount" query={query} onSort={sortBy} numeric />
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    {payments.data.items.map((payment) => (
                      <tr key={payment.id} className={open === payment.id ? 'selected' : undefined}>
                        <td className="row-title">
                          {payment.description}
                          {/* Where the secondary columns do not fit they are hidden, and this line replaces them */}
                          <span className="narrow-only muted">
                            {payment.categoryName} · {formatDate(payment.firstDueDate)} · {payment.paidInstallments} de{' '}
                            {payment.installmentCount} pagadas · {priorityLabels[payment.priority]}
                          </span>
                        </td>
                        <td className="secondary">{payment.categoryName}</td>
                        <td className="secondary">{formatDate(payment.firstDueDate)}</td>
                        <td className="secondary">
                          {payment.paidInstallments} de {payment.installmentCount}
                        </td>
                        <td className="secondary">{priorityLabels[payment.priority]}</td>
                        <td className="number row-amount">{money(payment.totalAmount)}</td>
                        <td className="actions">
                          <button type="button" className="button secondary small" onClick={() => setOpen(payment.id)}>
                            Abrir
                          </button>
                          <button type="button" className="button quiet small" disabled={busy} onClick={() => remove(payment)}>
                            Eliminar
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="pager">
                <button type="button" className="button secondary small" disabled={query.page <= 1} onClick={() => change({ page: query.page - 1 })}>
                  Anterior
                </button>
                <span>
                  Página {query.page} de {pageCount} · {payments.data.total} {payments.data.total === 1 ? 'pago' : 'pagos'}
                </span>
                <button type="button" className="button secondary small" disabled={query.page >= pageCount} onClick={() => change({ page: query.page + 1 })}>
                  Siguiente
                </button>
              </div>
            </>
          )}
        </section>
      ) : null}
    </>
  )
}

type SortHeaderProps = {
  label: string
  column: SortBy
  query: ListQuery
  onSort: (column: SortBy) => void
  numeric?: boolean
  secondary?: boolean // its column is hidden where the table does not fit
}

// A column title that sorts the list when clicked: first ascending, then descending.
function SortHeader({ label, column, query, onSort, numeric, secondary }: SortHeaderProps) {
  const active = query.sortBy === column
  const ascending = query.sortDir === 'asc'

  return (
    <th
      className={numeric ? 'number' : secondary ? 'secondary' : undefined}
      aria-sort={active ? (ascending ? 'ascending' : 'descending') : undefined}
    >
      <button type="button" className={active ? 'sort active' : 'sort'} onClick={() => onSort(column)}>
        {label}
        <span aria-hidden="true">{active ? (ascending ? ' ▲' : ' ▼') : ' ↕'}</span>
      </button>
    </th>
  )
}

type NewPaymentFormProps = { categories: Category[]; onCreated: (payment: Payment) => void; onCancel: () => void }

function NewPaymentForm({ categories, onCreated, onCancel }: NewPaymentFormProps) {
  const [description, setDescription] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [totalAmount, setTotalAmount] = useState('')
  const [installmentCount, setInstallmentCount] = useState('1')
  const [firstDueDate, setFirstDueDate] = useState(todayIso())
  const [priority, setPriority] = useState<Priority>('Esencial')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [saving, setSaving] = useState(false)

  const total = Number(totalAmount)
  const count = Number(installmentCount)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    try {
      // The API saves the payment and all its installments together, or nothing at all.
      const payment = await api.post<Payment>('/payment-commitments', {
        description,
        categoryId: numberOrNull(categoryId),
        totalAmount: numberOrNull(totalAmount),
        firstDueDate: firstDueDate || null,
        installmentCount: numberOrNull(installmentCount),
        priority,
      })
      onCreated(payment)
    } catch (error) {
      setErrors(toFormErrors(error))
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="card form" onSubmit={handleSubmit} noValidate>
      <h2>Nuevo pago</h2>
      <div className="form-grid">
        <Field label="Descripción" errors={errors.fields.description}>
          <input value={description} onChange={(event) => setDescription(event.target.value)} placeholder="Por ejemplo: alquiler" autoFocus />
        </Field>
        <Field label="Categoría" errors={errors.fields.categoryId}>
          <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
            <option value="">Elige una categoría</option>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Monto total" errors={errors.fields.totalAmount}>
          <input type="number" step="0.01" value={totalAmount} onChange={(event) => setTotalAmount(event.target.value)} />
        </Field>
        <Field label="Número de cuotas" errors={errors.fields.installmentCount}>
          <input type="number" step="1" min="1" max="60" value={installmentCount} onChange={(event) => setInstallmentCount(event.target.value)} />
        </Field>
        <Field label="Primer vencimiento" errors={errors.fields.firstDueDate}>
          <input type="date" value={firstDueDate} onChange={(event) => setFirstDueDate(event.target.value)} />
        </Field>
        <Field label="Prioridad" errors={errors.fields.priority}>
          <select value={priority} onChange={(event) => setPriority(event.target.value as Priority)}>
            {Object.entries(priorityLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </Field>
      </div>
      {total > 0 && count > 1 ? (
        <p className="muted">
          Se crearán {count} cuotas mensuales de {money(total / count)} aproximadamente.
        </p>
      ) : null}
      {errors.message ? <Note kind="error">{errors.message}</Note> : null}
      <div className="button-row">
        <button className="button" disabled={saving}>
          Guardar pago
        </button>
        <button type="button" className="button secondary" onClick={onCancel}>
          Cancelar
        </button>
      </div>
    </form>
  )
}
