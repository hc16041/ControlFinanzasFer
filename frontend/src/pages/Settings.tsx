import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type Account,
  type AccountType,
  type AdjustmentResult,
  type Category,
  type CategoryKind,
} from '../api/client'
import { AdjustBalanceModal } from '../components/AdjustBalanceModal'
import { Modal } from '../components/Modal'
import { PushNotificationsCard } from '../components/PushNotificationsCard'
import { useToast } from '../components/Toast'
import { formatMoney } from '../lib/format'
import { ACCOUNT_TYPE_LABELS } from '../lib/transactions'

type AccountModalState = { mode: 'create' } | { mode: 'edit'; account: Account } | null

export function Settings() {
  const { showToast } = useToast()
  const [accounts, setAccounts] = useState<Account[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [accountModal, setAccountModal] = useState<AccountModalState>(null)
  const [adjusting, setAdjusting] = useState<Account | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  const [newCategoryName, setNewCategoryName] = useState('')
  const [newCategoryKind, setNewCategoryKind] = useState<CategoryKind>('expense')
  const [categoryError, setCategoryError] = useState<string | null>(null)
  const [categoryBusy, setCategoryBusy] = useState(false)
  const [editingCategory, setEditingCategory] = useState<Category | null>(null)
  const [editCategoryName, setEditCategoryName] = useState('')
  const [editCategoryError, setEditCategoryError] = useState<string | null>(null)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([api.getAccounts(true), api.getCategories(true)])
      .then(([accountData, categoryData]) => {
        if (active) {
          setAccounts(accountData)
          setCategories(categoryData)
        }
      })
      .catch((err) => {
        if (active) setError(errorMessage(err))
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [reloadKey])

  async function setAccountArchived(account: Account, archived: boolean) {
    try {
      if (archived) {
        await api.archiveAccount(account.id)
        showToast('Cuenta archivada.', 'info')
      } else {
        await api.restoreAccount(account.id)
        showToast('Cuenta reactivada.')
      }
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    }
  }

  async function addCategory(event: FormEvent) {
    event.preventDefault()
    setCategoryError(null)
    const name = newCategoryName.trim()
    if (!name) {
      setCategoryError('El nombre es obligatorio.')
      return
    }
    setCategoryBusy(true)
    try {
      await api.createCategory({ name, kind: newCategoryKind })
      showToast('Categoría creada.')
      setNewCategoryName('')
      reload()
    } catch (err) {
      setCategoryError(errorMessage(err))
    } finally {
      setCategoryBusy(false)
    }
  }

  function openCategoryEdit(category: Category) {
    setEditingCategory(category)
    setEditCategoryName(category.name)
    setEditCategoryError(null)
  }

  async function saveCategoryEdit(event: FormEvent) {
    event.preventDefault()
    if (!editingCategory) return
    const name = editCategoryName.trim()
    if (!name) {
      setEditCategoryError('El nombre es obligatorio.')
      return
    }
    setCategoryBusy(true)
    setEditCategoryError(null)
    try {
      await api.updateCategory(editingCategory.id, { name })
      setEditingCategory(null)
      showToast('Categoría actualizada.')
      reload()
    } catch (err) {
      setEditCategoryError(errorMessage(err))
    } finally {
      setCategoryBusy(false)
    }
  }

  async function setCategoryArchived(category: Category, archived: boolean) {
    try {
      if (archived) {
        await api.archiveCategory(category.id)
        showToast('Categoría archivada.', 'info')
      } else {
        await api.restoreCategory(category.id)
        showToast('Categoría reactivada.')
      }
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    }
  }

  function handleAccountSaved(account: Account) {
    setAccountModal(null)
    showToast(account.isArchived ? 'Cuenta actualizada.' : 'Cuenta guardada.')
    reload()
  }

  function handleAdjusted(_result: AdjustmentResult) {
    setAdjusting(null)
    showToast('Ajuste registrado.')
    reload()
  }

  const sortedAccounts = [...accounts].sort(
    (left, right) => Number(left.isArchived) - Number(right.isArchived),
  )
  const expenseCategories = categories.filter((category) => category.kind === 'expense')
  const incomeCategories = categories.filter((category) => category.kind === 'income')

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Configuración</h2>
          <p className="page-sub">Cuentas, tarjetas, categorías y notificaciones.</p>
        </div>
      </div>

      {error && (
        <div className="error-box" role="alert">
          <p>{error}</p>
          <button type="button" className="secondary small" onClick={reload}>
            Reintentar
          </button>
        </div>
      )}

      <PushNotificationsCard />

      <div className="card">
        <div className="section-head">
          <div>
            <h3>Cuentas y tarjetas</h3>
            <p className="muted">Efectivo, banco, tarjetas y la cuenta de ahorro.</p>
          </div>
          <button type="button" onClick={() => setAccountModal({ mode: 'create' })}>
            Nueva cuenta
          </button>
        </div>

        {loading && accounts.length === 0 ? (
          <p className="muted">Cargando cuentas…</p>
        ) : sortedAccounts.length === 0 ? (
          <p className="empty">Todavía no hay cuentas.</p>
        ) : (
          <ul className="settings-list">
            {sortedAccounts.map((account) => (
              <li key={account.id} className={`settings-row${account.isArchived ? ' archived' : ''}`}>
                <div className="settings-main">
                  <div className="settings-title">
                    <strong>{account.name}</strong>
                    <span className="badge">{ACCOUNT_TYPE_LABELS[account.type]}</span>
                    {account.isArchived && <span className="badge muted-badge">Archivada</span>}
                  </div>
                  <div className="settings-sub muted num">
                    {account.type === 'card' ? (
                      <>
                        Deuda: {formatMoney(account.debt ?? 0)} · Límite:{' '}
                        {account.creditLimit === null ? 'sin límite' : formatMoney(account.creditLimit)} ·
                        Corte: {account.cutoffDay ?? '—'} · Pago: {account.dueDay ?? '—'}
                      </>
                    ) : (
                      <>Saldo: {formatMoney(account.balance)}</>
                    )}
                  </div>
                </div>
                <div className="tx-actions">
                  <button
                    type="button"
                    className="secondary small"
                    onClick={() => setAccountModal({ mode: 'edit', account })}
                  >
                    Editar
                  </button>
                  {!account.isArchived && (
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setAdjusting(account)}
                    >
                      Ajustar saldo
                    </button>
                  )}
                  {account.type !== 'savings' && (
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => void setAccountArchived(account, !account.isArchived)}
                    >
                      {account.isArchived ? 'Reactivar' : 'Archivar'}
                    </button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      </div>

      <div className="card">
        <h3>Categorías</h3>
        <form className="form-grid category-add-form" onSubmit={addCategory} noValidate>
          <label className="field">
            <span>Nombre</span>
            <input
              type="text"
              maxLength={80}
              placeholder="Ej. Comida"
              value={newCategoryName}
              onChange={(event) => setNewCategoryName(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Tipo</span>
            <select
              value={newCategoryKind}
              onChange={(event) => setNewCategoryKind(event.target.value as CategoryKind)}
            >
              <option value="expense">Gasto</option>
              <option value="income">Ingreso</option>
            </select>
          </label>
          <div className="form-submit">
            <button type="submit" disabled={categoryBusy}>
              {categoryBusy ? 'Guardando…' : 'Agregar categoría'}
            </button>
          </div>
        </form>
        {categoryError && (
          <p className="field-error" role="alert">
            {categoryError}
          </p>
        )}

        <div className="category-columns">
          <CategoryList
            title="Gastos"
            items={expenseCategories}
            onEdit={openCategoryEdit}
            onToggleArchived={(category, archived) => void setCategoryArchived(category, archived)}
          />
          <CategoryList
            title="Ingresos"
            items={incomeCategories}
            onEdit={openCategoryEdit}
            onToggleArchived={(category, archived) => void setCategoryArchived(category, archived)}
          />
        </div>
      </div>

      {accountModal && (
        <AccountFormModal
          account={accountModal.mode === 'edit' ? accountModal.account : null}
          onClose={() => setAccountModal(null)}
          onSaved={handleAccountSaved}
        />
      )}

      {adjusting && (
        <AdjustBalanceModal account={adjusting} onClose={() => setAdjusting(null)} onSaved={handleAdjusted} />
      )}

      {editingCategory && (
        <Modal title="Editar categoría" onClose={() => setEditingCategory(null)}>
          <form onSubmit={saveCategoryEdit} noValidate>
            <label className="field">
              <span>Nombre</span>
              <input
                type="text"
                maxLength={80}
                value={editCategoryName}
                onChange={(event) => setEditCategoryName(event.target.value)}
                required
              />
            </label>
            {editCategoryError && (
              <p className="field-error" role="alert">
                {editCategoryError}
              </p>
            )}
            <div className="actions end">
              <button
                type="button"
                className="secondary"
                onClick={() => setEditingCategory(null)}
                disabled={categoryBusy}
              >
                Cancelar
              </button>
              <button type="submit" disabled={categoryBusy}>
                {categoryBusy ? 'Guardando…' : 'Guardar'}
              </button>
            </div>
          </form>
        </Modal>
      )}
    </section>
  )
}

function CategoryList({
  title,
  items,
  onEdit,
  onToggleArchived,
}: {
  title: string
  items: Category[]
  onEdit: (category: Category) => void
  onToggleArchived: (category: Category, archived: boolean) => void
}) {
  return (
    <div>
      <h4 className="category-heading">{title}</h4>
      {items.length === 0 ? (
        <p className="muted small">Sin categorías.</p>
      ) : (
        <ul className="category-list">
          {items.map((category) => (
            <li key={category.id} className={`category-row${category.isArchived ? ' archived' : ''}`}>
              <span>
                {category.name}
                {category.isArchived && <span className="badge muted-badge">Archivada</span>}
              </span>
              <div className="tx-actions">
                <button type="button" className="secondary small" onClick={() => onEdit(category)}>
                  Editar
                </button>
                <button
                  type="button"
                  className="secondary small"
                  onClick={() => onToggleArchived(category, !category.isArchived)}
                >
                  {category.isArchived ? 'Reactivar' : 'Archivar'}
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function AccountFormModal({
  account,
  onClose,
  onSaved,
}: {
  account: Account | null
  onClose: () => void
  onSaved: (account: Account) => void
}) {
  const isEdit = Boolean(account)
  const [name, setName] = useState(account?.name ?? '')
  const [type, setType] = useState<Exclude<AccountType, 'savings'>>(() =>
    account && account.type !== 'savings' ? account.type : 'bank',
  )
  const [initialAmount, setInitialAmount] = useState('')
  const [creditLimit, setCreditLimit] = useState(
    account?.creditLimit !== null && account?.creditLimit !== undefined ? String(account.creditLimit) : '',
  )
  const [cutoffDay, setCutoffDay] = useState(account?.cutoffDay ? String(account.cutoffDay) : '')
  const [dueDay, setDueDay] = useState(account?.dueDay ? String(account.dueDay) : '')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const isCard = account ? account.type === 'card' : type === 'card'
  const typeLocked = isEdit

  function parseOptionalNumber(value: string): number | null {
    if (!value.trim()) return null
    const numeric = Number(value)
    return Number.isFinite(numeric) ? numeric : Number.NaN
  }

  function parseOptionalDay(value: string): number | null {
    if (!value.trim()) return null
    const numeric = Number(value)
    return Number.isInteger(numeric) ? numeric : Number.NaN
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const trimmedName = name.trim()
    if (!trimmedName) {
      setError('El nombre es obligatorio.')
      return
    }

    setBusy(true)
    try {
      if (account) {
        const payload: { name: string; creditLimit?: number | null; cutoffDay?: number | null; dueDay?: number | null } = {
          name: trimmedName,
        }
        if (isCard) {
          const limit = parseOptionalNumber(creditLimit)
          const cutoff = parseOptionalDay(cutoffDay)
          const due = parseOptionalDay(dueDay)
          if (Number.isNaN(limit) || (limit !== null && limit <= 0)) {
            setError('El límite debe ser un número mayor que cero.')
            return
          }
          if ((cutoff !== null && Number.isNaN(cutoff)) || (due !== null && Number.isNaN(due))) {
            setError('Los días de corte y pago deben ser números enteros.')
            return
          }
          if ((cutoff !== null && (cutoff < 1 || cutoff > 31)) || (due !== null && (due < 1 || due > 31))) {
            setError('Los días de corte y pago deben estar entre 1 y 31.')
            return
          }
          payload.creditLimit = limit
          payload.cutoffDay = cutoff
          payload.dueDay = due
        }
        const saved = await api.updateAccount(account.id, payload)
        onSaved(saved)
      } else {
        const initial = parseOptionalNumber(initialAmount)
        if (Number.isNaN(initial)) {
          setError('El monto inicial debe ser un número.')
          return
        }
        if (type === 'card' && initial !== null && initial < 0) {
          setError('La deuda inicial no puede ser negativa.')
          return
        }
        let limit: number | null = null
        let cutoff: number | null = null
        let due: number | null = null
        if (type === 'card') {
          limit = parseOptionalNumber(creditLimit)
          cutoff = parseOptionalDay(cutoffDay)
          due = parseOptionalDay(dueDay)
          if (Number.isNaN(limit) || (limit !== null && limit <= 0)) {
            setError('El límite debe ser un número mayor que cero.')
            return
          }
          if ((cutoff !== null && Number.isNaN(cutoff)) || (due !== null && Number.isNaN(due))) {
            setError('Los días de corte y pago deben ser números enteros.')
            return
          }
          if ((cutoff !== null && (cutoff < 1 || cutoff > 31)) || (due !== null && (due < 1 || due > 31))) {
            setError('Los días de corte y pago deben estar entre 1 y 31.')
            return
          }
        }
        const saved = await api.createAccount({
          name: trimmedName,
          type,
          initialAmount: initial ?? undefined,
          creditLimit: limit,
          cutoffDay: cutoff,
          dueDay: due,
        })
        onSaved(saved)
      }
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={isEdit ? (isCard ? 'Editar tarjeta' : 'Editar cuenta') : 'Nueva cuenta'} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>Nombre</span>
            <input
              type="text"
              maxLength={80}
              placeholder="Ej. Banco, Efectivo, BAC"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
            />
          </label>

          {!typeLocked && (
            <label className="field">
              <span>Tipo</span>
              <select
                value={type}
                onChange={(event) => setType(event.target.value as Exclude<AccountType, 'savings'>)}
              >
                <option value="cash">Efectivo</option>
                <option value="bank">Banco</option>
                <option value="card">Tarjeta de crédito</option>
              </select>
            </label>
          )}

          {!isEdit && (
            <label className="field">
              <span>{isCard ? 'Deuda inicial (US$)' : 'Saldo inicial (US$)'}</span>
              <input
                type="number"
                inputMode="decimal"
                step="0.01"
                min={isCard ? 0 : undefined}
                placeholder="0.00"
                value={initialAmount}
                onChange={(event) => setInitialAmount(event.target.value)}
              />
            </label>
          )}

          {isCard && (
            <>
              <label className="field">
                <span>Límite de crédito (opcional)</span>
                <input
                  type="number"
                  inputMode="decimal"
                  min="0.01"
                  step="0.01"
                  placeholder="0.00"
                  value={creditLimit}
                  onChange={(event) => setCreditLimit(event.target.value)}
                />
              </label>
              <label className="field">
                <span>Día de corte (1–31)</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min="1"
                  max="31"
                  step="1"
                  placeholder="Ej. 20"
                  value={cutoffDay}
                  onChange={(event) => setCutoffDay(event.target.value)}
                />
              </label>
              <label className="field">
                <span>Día de pago (1–31)</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min="1"
                  max="31"
                  step="1"
                  placeholder="Ej. 16"
                  value={dueDay}
                  onChange={(event) => setDueDay(event.target.value)}
                />
              </label>
            </>
          )}
        </div>
        {!isEdit && (
          <p className="hint">
            La deuda inicial es lo que ya debes en la tarjeta hoy; el saldo inicial es el dinero que tienes
            en la cuenta. Después, los saldos se calculan con los movimientos.
          </p>
        )}
        {error && (
          <p className="field-error" role="alert">
            {error}
          </p>
        )}
        <div className="actions end">
          <button type="button" className="secondary" onClick={onClose} disabled={busy}>
            Cancelar
          </button>
          <button type="submit" disabled={busy}>
            {busy ? 'Guardando…' : 'Guardar'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
