import { useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type Account,
  type Category,
  type Transaction,
  type TransactionType,
} from '../api/client'
import { todayIso } from '../lib/format'
import { accountOptionLabel, TRANSACTION_TYPE_LABELS } from '../lib/transactions'

interface MovementFormProps {
  accounts: Account[]
  categories: Category[]
  editing?: Transaction
  initialType?: TransactionType
  initialFromAccountId?: string
  initialToAccountId?: string
  initialCategoryId?: string
  initialAmount?: string
  initialDate?: string
  initialNote?: string
  lockType?: boolean
  submitLabel?: string
  onSaved: (transaction: Transaction) => void
  onCancel?: () => void
}

interface SelectOption {
  id: string
  label: string
}

function readLastAccountId(): string | null {
  try {
    return localStorage.getItem('cf-last-account')
  } catch {
    return null
  }
}

function rememberLastAccount(id: string): void {
  try {
    localStorage.setItem('cf-last-account', id)
  } catch {
    // Storage can be unavailable; ignoring it only loses the convenience default.
  }
}

function withCurrent(options: SelectOption[], id: string | null, name: string | null): SelectOption[] {
  if (!id || options.some((option) => option.id === id)) return options
  return [...options, { id, label: name ? `${name} (archivada)` : 'Cuenta' }]
}

export function MovementForm({
  accounts,
  categories,
  editing,
  initialType,
  initialFromAccountId,
  initialToAccountId,
  initialCategoryId,
  initialAmount,
  initialDate,
  initialNote,
  lockType = false,
  submitLabel,
  onSaved,
  onCancel,
}: MovementFormProps) {
  const activeAccounts = accounts.filter((account) => !account.isArchived)
  const defaultTransferSource =
    activeAccounts.find((account) => account.type === 'bank' || account.type === 'cash')?.id ??
    activeAccounts.find((account) => account.type === 'savings')?.id ??
    ''

  const [type, setType] = useState<TransactionType>(() => editing?.type ?? initialType ?? 'expense')
  const [amount, setAmount] = useState(() => (editing ? String(editing.amount) : initialAmount ?? ''))
  const [date, setDate] = useState(() => editing?.date ?? initialDate ?? todayIso())
  const [categoryId, setCategoryId] = useState(() => editing?.categoryId ?? initialCategoryId ?? '')
  const [fromAccountId, setFromAccountId] = useState(() => {
    if (editing) return editing.fromAccountId ?? ''
    if (initialFromAccountId !== undefined) return initialFromAccountId
    const initial = initialType ?? 'expense'
    if (initial === 'transfer') return defaultTransferSource
    if (initial === 'expense') {
      const lastUsed = readLastAccountId()
      return activeAccounts.find((account) => account.id === lastUsed)?.id ?? ''
    }
    return ''
  })
  const [toAccountId, setToAccountId] = useState(() => {
    if (editing) return editing.toAccountId ?? ''
    if (initialToAccountId !== undefined) return initialToAccountId
    const initial = initialType ?? 'expense'
    if (initial === 'income') {
      const lastUsed = readLastAccountId()
      return activeAccounts.find((account) => account.id === lastUsed)?.id ?? ''
    }
    return ''
  })
  const [note, setNote] = useState(() => editing?.note ?? initialNote ?? '')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const isEditing = Boolean(editing)
  const typeLocked = isEditing || lockType
  const adjustmentSide: 'from' | 'to' =
    editing?.type === 'adjustment' && editing.toAccountId && !editing.fromAccountId ? 'to' : 'from'
  const adjustmentAccountId = adjustmentSide === 'from' ? fromAccountId : toAccountId

  const baseAccountOptions = activeAccounts.map((account) => ({
    id: account.id,
    label: accountOptionLabel(account),
  }))
  const fromOptions = editing
    ? withCurrent(baseAccountOptions, editing.fromAccountId, editing.fromAccountName)
    : baseAccountOptions
  const toOptions = editing
    ? withCurrent(baseAccountOptions, editing.toAccountId, editing.toAccountName)
    : baseAccountOptions

  const categoryKind = type === 'expense' ? 'expense' : 'income'
  const baseCategoryOptions = categories
    .filter((category) => !category.isArchived && category.kind === categoryKind)
    .map((category) => ({ id: category.id, label: category.name }))
  const categoryOptions = editing
    ? withCurrent(baseCategoryOptions, editing.categoryId, editing.categoryName)
    : baseCategoryOptions

  function changeType(next: TransactionType) {
    if (typeLocked || next === type) return
    setError(null)
    setType(next)
    setCategoryId('')
    if (next === 'expense' && !fromAccountId && toAccountId) {
      setFromAccountId(toAccountId)
    }
    if (next === 'income' && !toAccountId && fromAccountId) {
      setToAccountId(fromAccountId)
    }
    if (next === 'transfer' && !fromAccountId) {
      setFromAccountId(defaultTransferSource)
    }
  }

  function setAdjustmentAccount(id: string) {
    if (adjustmentSide === 'from') {
      setFromAccountId(id)
    } else {
      setToAccountId(id)
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)

    const numericAmount = Number(amount)
    if (!Number.isFinite(numericAmount) || numericAmount <= 0) {
      setError('Ingresa un monto mayor que cero.')
      return
    }
    if (!date) {
      setError('La fecha es obligatoria.')
      return
    }

    let payload: Parameters<typeof api.createTransaction>[0]
    if (type === 'expense') {
      if (!fromAccountId) {
        setError('Elige la cuenta o tarjeta.')
        return
      }
      if (!categoryId) {
        setError('Elige una categoría.')
        return
      }
      payload = {
        type,
        amount: numericAmount,
        date,
        fromAccountId,
        toAccountId: null,
        categoryId,
        note: note.trim() || null,
      }
    } else if (type === 'income') {
      if (!toAccountId) {
        setError('Elige la cuenta o tarjeta.')
        return
      }
      payload = {
        type,
        amount: numericAmount,
        date,
        fromAccountId: null,
        toAccountId,
        categoryId: categoryId || null,
        note: note.trim() || null,
      }
    } else if (type === 'transfer') {
      if (!fromAccountId || !toAccountId) {
        setError('Elige las dos cuentas.')
        return
      }
      if (fromAccountId === toAccountId) {
        setError('Las cuentas de origen y destino deben ser diferentes.')
        return
      }
      payload = {
        type,
        amount: numericAmount,
        date,
        fromAccountId,
        toAccountId,
        categoryId: null,
        note: note.trim() || null,
      }
    } else if (type === 'savings') {
      const savingsAccountId = fromAccountId || toAccountId
      if (!savingsAccountId) {
        setError('Elige la cuenta de ahorro.')
        return
      }
      payload = {
        type,
        amount: numericAmount,
        date,
        fromAccountId: fromAccountId || null,
        toAccountId: toAccountId || null,
        categoryId: null,
        note: note.trim() || null,
      }
    } else {
      if (!adjustmentAccountId) {
        setError('Elige una cuenta.')
        return
      }
      payload = {
        type,
        amount: numericAmount,
        date,
        fromAccountId: adjustmentSide === 'from' ? adjustmentAccountId : null,
        toAccountId: adjustmentSide === 'to' ? adjustmentAccountId : null,
        categoryId: null,
        note: note.trim() || null,
      }
    }

    setBusy(true)
    try {
      const saved = editing
        ? await api.updateTransaction(editing.id, payload)
        : await api.createTransaction(payload)
      if (!editing) {
        const usedAccount = payload.fromAccountId ?? payload.toAccountId
        if (usedAccount) rememberLastAccount(usedAccount)
        setAmount('')
        setCategoryId('')
        setNote('')
        setDate(todayIso())
      }
      onSaved(saved)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="movement-form" onSubmit={submit} noValidate aria-label="Movimiento">
      {!typeLocked ? (
        <div className="segmented" role="radiogroup" aria-label="Tipo de movimiento">
          {(['expense', 'income', 'transfer'] as const).map((option) => (
            <button
              key={option}
              type="button"
              role="radio"
              aria-checked={type === option}
              className={type === option ? 'active' : ''}
              onClick={() => changeType(option)}
            >
              {TRANSACTION_TYPE_LABELS[option]}
            </button>
          ))}
        </div>
      ) : (
        <p className="form-type-label">
          Tipo: <strong>{TRANSACTION_TYPE_LABELS[type]}</strong>
        </p>
      )}

      <div className="form-grid">
        <label className="field">
          <span>Monto (US$)</span>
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

        {(type === 'expense' || type === 'income') && (
          <label className="field">
            <span>Categoría</span>
            <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
              <option value="">{type === 'expense' ? 'Elige una categoría' : 'Sin categoría'}</option>
              {categoryOptions.map((option) => (
                <option key={option.id} value={option.id}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        )}

        {type === 'expense' && (
          <label className="field">
            <span>Cuenta o tarjeta</span>
            <select value={fromAccountId} onChange={(event) => setFromAccountId(event.target.value)}>
              <option value="">Elige una cuenta</option>
              {fromOptions.map((option) => (
                <option key={option.id} value={option.id}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        )}

        {type === 'income' && (
          <label className="field">
            <span>Cuenta o tarjeta</span>
            <select value={toAccountId} onChange={(event) => setToAccountId(event.target.value)}>
              <option value="">Elige una cuenta</option>
              {toOptions.map((option) => (
                <option key={option.id} value={option.id}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        )}

        {type === 'transfer' && (
          <>
            <label className="field">
              <span>Desde</span>
              <select value={fromAccountId} onChange={(event) => setFromAccountId(event.target.value)}>
                <option value="">Elige una cuenta</option>
                {fromOptions.map((option) => (
                  <option key={option.id} value={option.id}>
                    {option.label}
                  </option>
                ))}
              </select>
            </label>
            <label className="field">
              <span>Hacia</span>
              <select value={toAccountId} onChange={(event) => setToAccountId(event.target.value)}>
                <option value="">Elige una cuenta</option>
                {toOptions.map((option) => (
                  <option key={option.id} value={option.id}>
                    {option.label}
                  </option>
                ))}
              </select>
            </label>
            <p className="hint span-2">Para pagar una tarjeta, elige la tarjeta en «Hacia».</p>
          </>
        )}

        {type === 'adjustment' && (
          <label className="field">
            <span>Cuenta</span>
            <select
              value={adjustmentAccountId}
              onChange={(event) => setAdjustmentAccount(event.target.value)}
            >
              <option value="">Elige una cuenta</option>
              {(adjustmentSide === 'from' ? fromOptions : toOptions).map((option) => (
                <option key={option.id} value={option.id}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        )}

        {type === 'savings' && (
          <p className="hint span-2">
            Movimiento de ahorro ({toAccountId ? 'entrada' : 'salida'}). Al guardar se recalcula la
            meta de ahorro vinculada.
          </p>
        )}

        <label className="field">
          <span>Fecha</span>
          <input type="date" value={date} onChange={(event) => setDate(event.target.value)} required />
        </label>

        <label className="field span-2">
          <span>Nota (opcional)</span>
          <input
            type="text"
            maxLength={500}
            placeholder="Ej. super, pago BAC, devolución"
            value={note}
            onChange={(event) => setNote(event.target.value)}
          />
        </label>
      </div>

      {error && (
        <p className="field-error" role="alert">
          {error}
        </p>
      )}

      <div className="actions">
        <button type="submit" disabled={busy}>
          {busy ? 'Guardando…' : submitLabel ?? (editing ? 'Guardar cambios' : 'Guardar movimiento')}
        </button>
        {onCancel && (
          <button type="button" className="secondary" onClick={onCancel} disabled={busy}>
            Cancelar
          </button>
        )}
      </div>
    </form>
  )
}
