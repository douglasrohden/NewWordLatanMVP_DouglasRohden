import { useState } from 'react'
import type { SubmitEvent } from 'react'
import { api, errorMessage, noErrors, toFormErrors } from '../api.ts'
import type { FormErrors } from '../api.ts'
import { Field, LoadStatus, Note, PageHeader } from '../components/ui.tsx'
import type { Category, CategoryType } from '../types.ts'
import { useApi } from '../useApi.ts'

export default function CategoriesPage() {
  const { data: categories, error, reload } = useApi<Category[]>('/categories')
  const [editing, setEditing] = useState<Category | null>(null)
  // Goes up after every save: a new key makes React build the form again, empty.
  const [saves, setSaves] = useState(0)
  const [deleteError, setDeleteError] = useState<string>()
  const [busy, setBusy] = useState(false)

  async function remove(category: Category) {
    if (!window.confirm(`¿Eliminar la categoría "${category.name}"?`)) return

    setBusy(true)
    try {
      await api.delete(`/categories/${category.id}`)
      setDeleteError(undefined)
      if (editing?.id === category.id) setEditing(null)
    } catch (problem) {
      // A category that is in use cannot be deleted: the API answers 409 and explains why.
      setDeleteError(errorMessage(problem))
    } finally {
      setBusy(false)
    }
    reload()
  }

  return (
    <>
      <PageHeader title="Categorías" lead="Las categorías son compartidas: todos los usuarios eligen entre las que definas aquí." />
      <LoadStatus error={error} loading={!categories} />

      {categories ? (
        <>
          <CategoryForm
            key={`${editing?.id ?? 'new'}-${saves}`}
            category={editing}
            onSaved={() => {
              setEditing(null)
              setSaves((count) => count + 1)
              reload()
            }}
            onCancel={() => setEditing(null)}
          />

          <section className="card">
            <h2>Categorías existentes</h2>
            {deleteError ? <Note kind="error">{deleteError}</Note> : null}
            <div className="table-scroll">
              <table className="stack">
                <thead>
                  <tr>
                    <th>Nombre</th>
                    <th>Se usa en</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {categories.map((category) => (
                    <tr key={category.id}>
                      <td className="row-title">{category.name}</td>
                      <td data-label="Se usa en">{category.type === 'Ingreso' ? 'Ingresos' : 'Pagos'}</td>
                      <td className="actions">
                        <button type="button" className="button secondary small" onClick={() => setEditing(category)}>
                          Renombrar
                        </button>
                        <button type="button" className="button quiet small" disabled={busy} onClick={() => remove(category)}>
                          Eliminar
                        </button>
                      </td>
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

type CategoryFormProps = { category: Category | null; onSaved: () => void; onCancel: () => void }

function CategoryForm({ category, onSaved, onCancel }: CategoryFormProps) {
  const [name, setName] = useState(category?.name ?? '')
  const [type, setType] = useState<CategoryType>(category?.type ?? 'Pago')
  const [errors, setErrors] = useState<FormErrors>(noErrors)
  const [saving, setSaving] = useState(false)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    try {
      if (category) await api.put(`/categories/${category.id}`, { name })
      else await api.post('/categories', { name, type })
      onSaved()
    } catch (error) {
      setErrors(toFormErrors(error))
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="card form" onSubmit={handleSubmit} noValidate>
      <h2>{category ? 'Renombrar categoría' : 'Nueva categoría'}</h2>
      <div className="form-grid">
        <Field label="Nombre" errors={errors.fields.name}>
          <input value={name} onChange={(event) => setName(event.target.value)} />
        </Field>
        {/* The type cannot change once the category exists: payments and incomes already rely on it */}
        <Field label="Se usa en" errors={errors.fields.type}>
          <select value={type} onChange={(event) => setType(event.target.value as CategoryType)} disabled={category !== null}>
            <option value="Pago">Pagos</option>
            <option value="Ingreso">Ingresos</option>
          </select>
        </Field>
      </div>
      {errors.message ? <Note kind="error">{errors.message}</Note> : null}
      <div className="button-row">
        <button className="button" disabled={saving}>
          {category ? 'Guardar nombre' : 'Agregar categoría'}
        </button>
        {category ? (
          <button type="button" className="button secondary" onClick={onCancel}>
            Cancelar
          </button>
        ) : null}
      </div>
    </form>
  )
}
