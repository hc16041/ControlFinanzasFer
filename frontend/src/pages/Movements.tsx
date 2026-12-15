import { useCallback, useEffect, useState } from 'react'
import {
  api,
  errorMessage,
  type Account,
  type Category,
  type Transaction,
  type TransactionList,
} from '../api/client'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Modal } from '../components/Modal'
import { MonthNav } from '../components/MonthNav'
import { MovementForm } from '../components/MovementForm'
import { useToast } from '../components/Toast'
import { dateLong, dateShort, formatMoney, formatMonth, monthKey, monthRange } from '../lib/format'
import {
  TRANSACTION_TYPE_LABELS,
  transactionSignedAmount,
  transactionSubtitle,
  transactionTitle,
} from '../lib/transactions'

interface Filters {
  accountId: string
  categoryId: string
  type: string
}

const EMPTY_FILTERS: Filters = { accountId: '', categoryId: '', type: '' }

export function Movements() {
  const { showToast } = useToast()
  const [month, setMonth] = useState(() => monthKey())
  const [accounts, setAccounts] = useState<Account[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [filters, setFilters] = useState<Filters>(EMPTY_FILTERS)
  const [data, setData] = useState<TransactionList | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [editing, setEditing] = useState<Transaction | null>(null)
  const [deleting, setDeleting] = useState<Transaction | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    Promise.all([api.getAccounts(), api.getCategories()])
      .then(([accountData, categoryData]) => {
        if (active) {
          setAccounts(accountData)
          setCategories(categoryData)
        }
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
    const { from, to } = monthRange(month)
    api
      .getTransactions({
        from,
        to,
        accountId: filters.accountId || undefined,
        categoryId: filters.categoryId || undefined,
        type: filters.type || undefined,
      })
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
  }, [month, filters.accountId, filters.categoryId, filters.type, reloadKey])

  function handleSaved(saved: Transaction) {
    if (editing) {
      setEditing(null)
      showToast('Movimiento actualizado.')
    } else {
      showToast(`${TRANSACTION_TYPE_LABELS[saved.type]} guardado.`)
    }
    reload()
  }

  async function confirmDelete() {
    if (!deleting) return
    await api.deleteTransaction(deleting.id)
    setDeleting(null)
    showToast('Movimiento eliminado.', 'info')
    reload()
  }

  const hasFilters = Boolean(filters.accountId || filters.categoryId || filters.type)
  const net = (data?.totalIncome ?? 0) - (data?.totalExpenses ?? 0)

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Movimientos</h2>
          <p className="page-sub">
            Registra gastos, ingresos y transferencias. Los saldos se calculan solos.
          </p>
        </div>
        <MonthNav month={month} onChange={setMonth} />
      </div>

      <section className="entry-panel" aria-label="Nuevo movimiento">
        <div className="entry-head">
          <h3>Nuevo movimiento</h3>
          <span className="muted small">Captura rápida</span>
        </div>
        <MovementForm accounts={accounts} categories={categories} onSaved={handleSaved} />
      </section>

      <div className="metrics metrics-three">
        <div className="metric">
          <span>Gastos del mes</span>
          <strong className="num negative">{formatMoney(data?.totalExpenses ?? 0)}</strong>
        </div>
        <div className="metric">
          <span>Ingresos del mes</span>
          <strong className="num positive">{formatMoney(data?.totalIncome ?? 0)}</strong>
        </div>
        <div className="metric">
          <span>Neto</span>
          <strong className={`num ${net < 0 ? 'negative' : 'positive'}`}>
            {formatMoney(net, { signed: true })}
          </strong>
        </div>
      </div>

      <section className="ledger-panel">
        <div className="list-head">
          <h3>Movimientos de {formatMonth(month)}</h3>
          {data && (
            <span className="muted">
              {data.items.length} movimiento{data.items.length === 1 ? '' : 's'}
            </span>
          )}
        </div>

        <div className="filters-row">
          <label className="field">
            <span>Cuenta</span>
            <select
              value={filters.accountId}
              onChange={(event) => setFilters({ ...filters, accountId: event.target.value })}
            >
              <option value="">Todas</option>
              {accounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {account.name}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span>Categoría</span>
            <select
              value={filters.categoryId}
              onChange={(event) => setFilters({ ...filters, categoryId: event.target.value })}
            >
              <option value="">Todas</option>
              {categories.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span>Tipo</span>
            <select
              value={filters.type}
              onChange={(event) => setFilters({ ...filters, type: event.target.value })}
            >
              <option value="">Todos</option>
              <option value="expense">Gasto</option>
              <option value="income">Ingreso</option>
              <option value="transfer">Transferencia</option>
              <option value="adjustment">Ajuste</option>
              <option value="savings">Ahorro</option>
            </select>
          </label>
          {hasFilters && (
            <button type="button" className="secondary small clear-filters" onClick={() => setFilters(EMPTY_FILTERS)}>
              Limpiar filtros
            </button>
          )}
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
          <p className="muted">Cargando movimientos…</p>
        ) : data && data.items.length === 0 ? (
          <p className="empty">No hay movimientos para estos filtros.</p>
        ) : data ? (
          <ul className="tx-list">
            {data.items.map((transaction) => {
              const signed = transactionSignedAmount(transaction)
              return (
                <li key={transaction.id} className="tx-row">
                  <span className={`tx-dot tx-${transaction.type}`} aria-hidden="true" />
                  <div className="tx-main">
                    <div className="tx-title">
                      {transactionTitle(transaction)}{' '}
                      <span className="muted small">· {TRANSACTION_TYPE_LABELS[transaction.type]}</span>
                    </div>
                    <div className="tx-sub muted">
                      <span className="num">{dateShort(transaction.date)}</span>
                      {transactionSubtitle(transaction) ? ` · ${transactionSubtitle(transaction)}` : ''}
                    </div>
                  </div>
                  <div
                    className={`tx-amount num ${
                      signed === null ? 'neutral' : signed < 0 ? 'negative' : 'positive'
                    }`}
                  >
                    {signed === null ? formatMoney(transaction.amount) : formatMoney(signed, { signed: true })}
                  </div>
                  <div className="tx-actions">
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setEditing(transaction)}
                    >
                      Editar
                    </button>
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setDeleting(transaction)}
                    >
                      Eliminar
                    </button>
                  </div>
                </li>
              )
            })}
          </ul>
        ) : null}
      </section>

      {editing && (
        <Modal title="Editar movimiento" onClose={() => setEditing(null)}>
          <MovementForm
            accounts={accounts}
            categories={categories}
            editing={editing}
            onSaved={handleSaved}
            onCancel={() => setEditing(null)}
          />
        </Modal>
      )}

      {deleting && (
        <ConfirmDialog
          title="¿Eliminar movimiento?"
          message={`Se eliminará "${transactionTitle(deleting)}" del ${dateLong(deleting.date)} y se recalcularán los saldos y el presupuesto.`}
          onCancel={() => setDeleting(null)}
          onConfirm={confirmDelete}
        />
      )}
    </section>
  )
}
