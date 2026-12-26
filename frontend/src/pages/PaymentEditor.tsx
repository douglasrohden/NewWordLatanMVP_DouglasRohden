import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, ApiError, errorMessage, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { Chip, Field, LoadStatus, Note } from '../components/ui.tsx'
import { formatDate, money, numberOrNull, todayIso } from '../format.ts'
import { priorityLabels } from '../types.ts'
import type { Category, Installment, Payment, Priority } from '../types.ts'
import { useApi } from '../useApi.ts'

type PaymentEditorProps = { id: number; categories: Category[]; onChanged: () => void; onClose: () => void }

// One payment: the form to edit it and the list of its installments.
export function PaymentEditor({ id, categories, onChanged, onClose }: PaymentEditorProps) {
  const { data: payment, error, reload } = useApi<Payment>(`/payment-commitments/${id}`)
  const [notice, setNotice] = useState<string>()
  const [payError, setPayError] = useState<string>()
  const [busy, setBusy] = useState(false)
  const today = todayIso()

  async function pay(installment: Installment) {
    const question = `¿Marcar como pagada la cuota ${installment.number}? Se descontarán ${money(installment.amount)} de tu saldo.`
    if (!window.confirm(question)) return

    setBusy(true)
    try {
      await api.post(`/payment-commitments/${id}/installments/${installment.number}/pay`)
      setPayError(undefined)
    } catch (problem) {
      setPayError(errorMessage(problem))
    } finally {
      setBusy(false)
    }
    reload()
    onChanged()
  }

  return (
    <section className="card">
      <div className="card-heading">
        <h2>{payment ? payment.description : 'Pago'}</h2>
        <button type="button" className="button secondary small" onClick={onClose}>
          Cerrar
        </button>
      </div>
      <LoadStatus error={error} loading={!payment} />

      {payment ? (
        <>
          <p className="muted">
            {money(payment.totalAmount)} en {payment.installmentCount} {payment.installmentCount === 1 ? 'cuota' : 'cuotas'}, desde el{' '}
            {formatDate(payment.firstDueDate)}. Estos tres datos no se pueden cambiar: para corregirlos, elimina el pago y créalo de nuevo.
            Si ya pagaste alguna cuota, crea el nuevo solo con las que faltan (su total, cuántas son y el próximo vencimiento): lo pagado ya
            salió de tu saldo.
          </p>
          {notice ? <Note kind="success">{notice}</Note> : null}

          {/* The form starts again when the saved data it edits changes. Paying an installment changes only the
              version, so what was typed and not saved yet stays on screen. */}
          <PaymentEditForm
            key={JSON.stringify([payment.description, payment.categoryId, payment.priority])}
            payment={payment}
            categories={categories}
            onSubmit={() => setNotice(undefined)}
            onSaved={() => {
              setNotice('Cambios guardados.')
              reload()
              onChanged()
            }}
            onReload={() => {
              reload()
              onChanged()
            }}
          />

          <h3>Cuotas</h3>
          {payError ? <Note kind="error">{payError}</Note> : null}
          <div className="table-scroll">
            <table className="stack">
              <thead>
                <tr>
                  <th>Cuota</th>
                  <th>Vence</th>
                  <th className="number">Monto</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {payment.installments.map((installment) => (
                  <tr key={installment.number}>
                    <td data-label="Cuota">
                      {installment.number} de {payment.installmentCount}
                    </td>
                    {/* the status sits next to the date; on a phone the two are the title of the row */}
                    <td className="row-title">
                      {formatDate(installment.dueDate)}{' '}
                      {installment.status === 'Pagada' ? (
                        <Chip kind="good">✓ Pagada</Chip>
                      ) : installment.dueDate < today ? (
                        <Chip kind="critical">⚠ Vencida</Chip>
                      ) : (
                        <Chip kind="neutral">Pendiente</Chip>
                      )}
                    </td>
                    <td className="number row-amount">{money(installment.amount)}</td>
                    <td className="actions">
                      {installment.status === 'Pendiente' ? (
                        <button type="button" className="button secondary small" disabled={busy} onClick={() => pay(installment)}>
                          Marcar como pagada
                        </button>
                      ) : null}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      ) : null}
    </section>
  )
}

type PaymentEditFormProps = {
  payment: Payment
  categories: Category[]
  onSubmit: () => void
  onSaved: () => void
  onReload: () => void
}

function PaymentEditForm({ payment, categories, onSubmit, onSaved, onReload }: PaymentEditFormProps) {
  const [description, setDescription] = useState(payment.description)
  const [categoryId, setCategoryId] = useState(String(payment.categoryId))
  const [priority, setPriority] = useState<Priority>(payment.priority)
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [conflict, setConflict] = useState(false)
  const [saving, setSaving] = useState(false)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    onSubmit()
    setErrors(noErrors)
    setConflict(false)
    setSaving(true)
    try {
      // The version says which copy of the payment these changes are based on.
      // If someone saved a newer one in the meantime, the API answers 409 and nothing is overwritten.
      await api.put(`/payment-commitments/${payment.id}`, { description, categoryId: numberOrNull(categoryId), priority, version: payment.version })
      onSaved()
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) setConflict(true)
      else setErrors(toFormErrors(error))
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="form" onSubmit={handleSubmit} noValidate>
      <div className="form-grid">
        <Field label="Descripción" errors={errors.fields.description}>
          {/* autoFocus also scrolls the editor into view: it opens above the list */}
          <input value={description} onChange={(event) => setDescription(event.target.value)} autoFocus />
        </Field>
        <Field label="Categoría" errors={errors.fields.categoryId}>
          <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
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

      {conflict ? (
        <Note kind="warning">
          <p>
            <strong>Este pago cambió mientras lo editabas.</strong> Otra persona o pestaña guardó antes que tú, así que tus cambios no se
            guardaron.
          </p>
          {/* If only the installments changed, the form is not restarted: the warning has to be closed here */}
          <button
            type="button"
            className="button secondary small"
            onClick={() => {
              setConflict(false)
              onReload()
            }}
          >
            Cargar la versión actual
          </button>
        </Note>
      ) : null}
      {errors.message ? <Note kind="error">{errors.message}</Note> : null}

      <div className="button-row">
        <button className="button" disabled={saving}>
          Guardar cambios
        </button>
      </div>
    </form>
  )
}
