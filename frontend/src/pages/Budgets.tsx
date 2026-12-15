import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type BudgetItem,
  type BudgetList,
  type Category,
} from '../api/client'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Modal } from '../components/Modal'
import { MonthNav } from '../components/MonthNav'
import { useToast } from '../components/Toast'
import { formatMoney, formatMonth, monthKey } from '../lib/format'

export function Budgets() {
  const { showToast } = useToast()
  const [month, setMonth] = useState(() => monthKey())
  const [data, setData] = useState<BudgetList | null>(null)
  const [categories, setCategories] = useState<Category[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [categoryId, setCategoryId] = useState('')
  const [amount, setAmount] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [copying, setCopying] = useState(false)
  const [editing, setEditing] = useState<BudgetItem | null>(null)
  const [editAmount, setEditAmount] = useState('')
  const [editError, setEditError] = useState<string | null>(null)
  const [deleting, setDeleting] = useState<BudgetItem | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    api
      .getCategories()
      .then((items) => {
        if (active) setCategories(items.filter((item) => item.kind === 'expense'))
      })
      .catch((err) => {
        if (active) setError(errorMessage(err))
      })
    return () => {
      active = false
    }
  }, [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    api
      .getBudgets(month)
      .then((result) => {
        if (active) setData(result)
      })
      .catch((err) => {
        if (active) {
          setError(errorMessage(err))
          setData(null)
        }
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [month, reloadKey])

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    if (!categoryId) {
      setFormError('Elige una categoría.')
      return
    }
    const numeric = Number(amount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setFormError('Ingresa un monto mayor que cero.')
      return
    }
    setBusy(true)
    try {
      await api.saveBudget({ month, categoryId, amount: numeric })
      showToast('Presupuesto guardado.')
      setCategoryId('')
      setAmount('')
      reload()
    } catch (err) {
      setFormError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  async function copyPrevious() {
    setCopying(true)
    setError(null)
    try {
      const result = await api.copyPreviousBudgets(month)
      if (result.copied > 0) {
        showToast(
          `${result.copied} presupuesto${result.copied === 1 ? '' : 's'} copiado${result.copied === 1 ? '' : 's'}.`,
        )
        reload()
      } else {
        showToast('No había presupuestos nuevos para copiar.', 'info')
      }
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setCopying(false)
    }
  }

  function openEdit(item: BudgetItem) {
    setEditing(item)
    setEditAmount(String(item.amount))
    setEditError(null)
  }

  async function saveEdit(event: FormEvent) {
    event.preventDefault()
    if (!editing) return
    const numeric = Number(editAmount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setEditError('Ingresa un monto mayor que cero.')
      return
    }
    setBusy(true)
    setEditError(null)
    try {
      await api.saveBudget({ month, categoryId: editing.categoryId, amount: numeric })
      setEditing(null)
      showToast('Presupuesto actualizado.')
      reload()
    } catch (err) {
      setEditError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  async function confirmDelete() {
    if (!deleting) return
    await api.deleteBudget(deleting.id)
    setDeleting(null)
    showToast('Presupuesto eliminado.', 'info')
    reload()
  }

  const items = data?.items ?? []
  const exceeded = items.filter((item) => item.spent > item.amount)
  const nearLimit = items.filter((item) => item.spent <= item.amount && item.amount > 0 && item.spent / item.amount >= 0.8)
  const totalRemaining = data?.totalRemaining ?? 0

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Presupuesto</h2>
          <p className="page-sub">Monto planeado por categoría contra el gasto real del mes.</p>
        </div>
        <div className="page-head-actions">
          <button type="button" className="secondary" onClick={() => void copyPrevious()} disabled={copying}>
            {copying ? 'Copiando…' : 'Copiar del mes anterior'}
          </button>
          <MonthNav month={month} onChange={setMonth} />
        </div>
      </div>

      <div className="metrics metrics-three">
        <div className="metric">
          <span>Presupuestado</span>
          <strong className="num">{formatMoney(data?.totalBudgeted ?? 0)}</strong>
        </div>
        <div className="metric">
          <span>Gastado</span>
          <strong className="num">{formatMoney(data?.totalSpent ?? 0)}</strong>
        </div>
        <div className="metric">
          <span>{totalRemaining < 0 ? 'Excedido en total' : 'Disponible'}</span>
          <strong className={`num ${totalRemaining < 0 ? 'negative' : 'positive'}`}>
            {formatMoney(Math.abs(totalRemaining))}
          </strong>
        </div>
      </div>

      {(exceeded.length > 0 || nearLimit.length > 0) && (
        <div className="alert-line" role="status">
          {exceeded.length > 0 && (
            <p>
              <strong className="negative">Excedidas:</strong> {exceeded.map((item) => item.categoryName).join(', ')}
            </p>
          )}
          {nearLimit.length > 0 && (
            <p>
              <strong className="warning-text">Cerca del límite (80 %):</strong>{' '}
              {nearLimit.map((item) => item.categoryName).join(', ')}
            </p>
          )}
        </div>
      )}

      <section className="budget-entry" aria-label="Agregar o actualizar presupuesto">
        <h3>Agregar o actualizar presupuesto</h3>
        <form className="form-grid" onSubmit={submit} noValidate>
          <label className="field">
            <span>Categoría</span>
            <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
              <option value="">Elige una categoría</option>
              {categories.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span>Monto mensual (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0.01"
              step="0.01"
              placeholder="0.00"
              value={amount}
              onChange={(event) => setAmount(event.target.value)}
              required
            />
          </label>
          <div className="form-submit">
            <button type="submit" disabled={busy}>
              {busy ? 'Guardando…' : 'Guardar presupuesto'}
            </button>
          </div>
        </form>
        <p className="hint">
          Si la categoría ya tiene presupuesto este mes, se actualiza. El gastado cuenta las compras del mes,
          incluidas las hechas con tarjeta; las transferencias y ajustes no suman.
        </p>
        {formError && (
          <p className="field-error" role="alert">
            {formError}
          </p>
        )}
      </section>

      <section className="ledger-panel">
        <div className="list-head">
          <h3>Presupuestos de {formatMonth(month)}</h3>
        </div>
        {error && (
          <div className="error-box" role="alert">
            <p>{error}</p>
            <button type="button" className="secondary small" onClick={reload}>
              Reintentar
            </button>
          </div>
        )}
        {loading && !data ? (
          <p className="muted">Cargando presupuestos…</p>
        ) : items.length === 0 ? (
          <p className="empty">Sin presupuestos para este mes.</p>
        ) : (
          <ul className="budget-list">
            {items.map((item) => {
              const ratio = item.amount > 0 ? item.spent / item.amount : 0
              const over = item.remaining < 0
              const near = !over && ratio >= 0.8
              return (
                <li key={item.id} className="budget-row">
                  <div className="budget-top">
                    <strong>{item.categoryName}</strong>
                    <span className="muted num">
                      {formatMoney(item.spent)} de {formatMoney(item.amount)}
                    </span>
                  </div>
                  <div className="progress" aria-hidden="true">
                    <span
                      className={`progress-fill${over ? ' over' : near ? ' near' : ''}`}
                      style={{ width: `${Math.min(100, Math.max(0, ratio * 100))}%` }}
                    />
                  </div>
                  <div className="budget-bottom">
                    <span className={over ? 'negative num' : 'muted num'}>
                      {over
                        ? `Excedido por ${formatMoney(Math.abs(item.remaining))}`
                        : `Quedan ${formatMoney(item.remaining)}`}
                    </span>
                    <div className="budget-badges">
                      {over && <span className="badge danger">100 %</span>}
                      {near && <span className="badge warning">80 %</span>}
                    </div>
                    <div className="tx-actions">
                      <button type="button" className="secondary small" onClick={() => openEdit(item)}>
                        Editar
                      </button>
                      <button type="button" className="secondary small" onClick={() => setDeleting(item)}>
                        Eliminar
                      </button>
                    </div>
                  </div>
                </li>
              )
            })}
          </ul>
        )}
      </section>

      {editing && (
        <Modal title={`Monto para ${editing.categoryName}`} onClose={() => setEditing(null)}>
          <form onSubmit={saveEdit} noValidate>
            <label className="field">
              <span>Monto mensual (US$)</span>
              <input
                type="number"
                inputMode="decimal"
                min="0.01"
                step="0.01"
                value={editAmount}
                onChange={(event) => setEditAmount(event.target.value)}
                required
              />
            </label>
            {editError && (
              <p className="field-error" role="alert">
                {editError}
              </p>
            )}
            <div className="actions end">
              <button type="button" className="secondary" onClick={() => setEditing(null)} disabled={busy}>
                Cancelar
              </button>
              <button type="submit" disabled={busy}>
                {busy ? 'Guardando…' : 'Guardar'}
              </button>
            </div>
          </form>
        </Modal>
      )}

      {deleting && (
        <ConfirmDialog
          title={`¿Eliminar el presupuesto de "${deleting.categoryName}"?`}
          message="Los gastos registrados no se borran; solo deja de existir el límite para este mes."
          onCancel={() => setDeleting(null)}
          onConfirm={confirmDelete}
        />
      )}
    </section>
  )
}
