import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api, errorMessage, type Account, type SavingsData } from '../api/client'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'
import { dateShort, formatMoney, todayIso } from '../lib/format'
import { accountOptionLabel } from '../lib/transactions'

type SavingsModal = 'entry' | 'withdrawal' | null

export function Savings() {
  const { showToast } = useToast()
  const [data, setData] = useState<SavingsData | null>(null)
  const [accounts, setAccounts] = useState<Account[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [modal, setModal] = useState<SavingsModal>(null)
  const [amount, setAmount] = useState('')
  const [date, setDate] = useState(() => todayIso())
  const [counterpartId, setCounterpartId] = useState('')
  const [note, setNote] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [reloadKey, setReloadKey] = useState(0)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([api.getSavings(), api.getAccounts()])
      .then(([savingsData, accountData]) => {
        if (active) {
          setData(savingsData)
          setAccounts(accountData)
        }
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
  }, [reloadKey])

  const counterpartAccounts = accounts.filter(
    (account) => !account.isArchived && (account.type === 'cash' || account.type === 'bank'),
  )

  function openModal(kind: Exclude<SavingsModal, null>) {
    setModal(kind)
    setAmount('')
    setDate(todayIso())
    setCounterpartId(counterpartAccounts[0]?.id ?? '')
    setNote('')
    setFormError(null)
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    if (!modal) return
    const numeric = Number(amount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setFormError('Ingresa un monto mayor que cero.')
      return
    }
    if (!counterpartId) {
      setFormError('Elige una cuenta de efectivo o banco.')
      return
    }
    if (!date) {
      setFormError('La fecha es obligatoria.')
      return
    }
    setBusy(true)
    try {
      if (modal === 'entry') {
        await api.addSavingsEntry({
          amount: numeric,
          date,
          fromAccountId: counterpartId,
          note: note.trim() || undefined,
        })
        showToast('Entrada a ahorro registrada.')
      } else {
        await api.withdrawSavings({
          amount: numeric,
          date,
          toAccountId: counterpartId,
          note: note.trim() || undefined,
        })
        showToast('Salida de ahorro registrada.')
      }
      setModal(null)
      reload()
    } catch (err) {
      setFormError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  const savingsAccountId = data?.account.id ?? ''

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Ahorro</h2>
          <p className="page-sub">Entradas y salidas de tu cuenta de ahorro.</p>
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

      {loading && !data ? (
        <p className="muted">Cargando ahorro…</p>
      ) : data ? (
        <>
          <div className="card savings-hero">
            <div>
              <span className="muted">Saldo de ahorro</span>
              <strong className="savings-balance num">{formatMoney(data.balance)}</strong>
              {counterpartAccounts.length === 0 && (
                <p className="hint">
                  Para mover ahorro necesitás al menos una cuenta de efectivo o banco creada en Configuración.
                </p>
              )}
            </div>
            <div className="actions">
              <button type="button" onClick={() => openModal('entry')} disabled={counterpartAccounts.length === 0}>
                Entrada
              </button>
              <button
                type="button"
                className="secondary"
                onClick={() => openModal('withdrawal')}
                disabled={counterpartAccounts.length === 0}
              >
                Salida
              </button>
            </div>
          </div>

          <div className="card">
            <div className="list-head">
              <h3>Movimientos de ahorro</h3>
              <span className="muted">
                {data.movements.length} movimiento{data.movements.length === 1 ? '' : 's'}
              </span>
            </div>
            {data.movements.length === 0 ? (
              <p className="empty">Todavía no hay entradas ni salidas de ahorro.</p>
            ) : (
              <ul className="tx-list">
                {data.movements.map((movement) => {
                  if (movement.type === 'adjustment') {
                    const incoming = movement.toAccountId === savingsAccountId
                    return (
                      <li key={movement.id} className="tx-row">
                        <span className="tx-dot tx-adjustment" aria-hidden="true" />
                        <div className="tx-main">
                          <div className="tx-title">Ajuste de ahorro</div>
                          <div className="tx-sub muted">
                            {dateShort(movement.date)}
                            {movement.note ? ` · ${movement.note}` : ''}
                          </div>
                        </div>
                        <div className={`tx-amount num ${incoming ? 'positive' : 'negative'}`}>
                          {formatMoney(incoming ? movement.amount : -movement.amount, { signed: true })}
                        </div>
                        <div />
                      </li>
                    )
                  }
                  const incoming = movement.toAccountId === savingsAccountId
                  const counterpart = incoming ? movement.fromAccountName : movement.toAccountName
                  return (
                    <li key={movement.id} className="tx-row">
                      <span className={`tx-dot tx-${incoming ? 'income' : 'expense'}`} aria-hidden="true" />
                      <div className="tx-main">
                        <div className="tx-title">{incoming ? 'Entrada' : 'Salida'}</div>
                        <div className="tx-sub muted">
                          {dateShort(movement.date)}
                          {counterpart ? ` · ${incoming ? 'desde' : 'hacia'} ${counterpart}` : ''}
                          {movement.note ? ` · ${movement.note}` : ''}
                        </div>
                      </div>
                      <div className={`tx-amount num ${incoming ? 'positive' : 'negative'}`}>
                        {formatMoney(incoming ? movement.amount : -movement.amount, { signed: true })}
                      </div>
                      <div />
                    </li>
                  )
                })}
              </ul>
            )}
          </div>
        </>
      ) : null}

      {modal && (
        <Modal
          title={modal === 'entry' ? 'Entrada a ahorro' : 'Salida de ahorro'}
          onClose={() => setModal(null)}
        >
          <form onSubmit={submit} noValidate>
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
              <label className="field">
                <span>{modal === 'entry' ? 'Desde cuenta' : 'Hacia cuenta'}</span>
                <select value={counterpartId} onChange={(event) => setCounterpartId(event.target.value)}>
                  <option value="">Elige una cuenta</option>
                  {counterpartAccounts.map((account) => (
                    <option key={account.id} value={account.id}>
                      {accountOptionLabel(account)}
                    </option>
                  ))}
                </select>
              </label>
              <label className="field">
                <span>Fecha</span>
                <input type="date" value={date} onChange={(event) => setDate(event.target.value)} required />
              </label>
              <label className="field">
                <span>Nota (opcional)</span>
                <input
                  type="text"
                  maxLength={500}
                  placeholder={modal === 'entry' ? 'Ej. ahorro del mes' : 'Ej. retiro para emergencia'}
                  value={note}
                  onChange={(event) => setNote(event.target.value)}
                />
              </label>
            </div>
            {formError && (
              <p className="field-error" role="alert">
                {formError}
              </p>
            )}
            <div className="actions end">
              <button type="button" className="secondary" onClick={() => setModal(null)} disabled={busy}>
                Cancelar
              </button>
              <button type="submit" disabled={busy}>
                {busy ? 'Guardando…' : modal === 'entry' ? 'Guardar entrada' : 'Guardar salida'}
              </button>
            </div>
          </form>
        </Modal>
      )}
    </section>
  )
}
