import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type Account,
  type SavingsData,
  type SavingsGoal,
} from '../api/client'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'
import { dateShort, formatMoney, todayIso } from '../lib/format'
import { accountOptionLabel } from '../lib/transactions'

type SavingsModal = 'entry' | 'withdrawal' | null
type GoalFormState = { mode: 'create' } | { mode: 'edit'; goal: SavingsGoal } | null
type GoalAmountState = { kind: 'contribution' | 'withdrawal'; goal: SavingsGoal } | null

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

  const [goals, setGoals] = useState<SavingsGoal[]>([])
  const [showArchivedGoals, setShowArchivedGoals] = useState(false)
  const [goalForm, setGoalForm] = useState<GoalFormState>(null)
  const [goalAmount, setGoalAmount] = useState<GoalAmountState>(null)
  const [goalHistory, setGoalHistory] = useState<SavingsGoal | null>(null)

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

  useEffect(() => {
    let active = true
    api
      .getSavingsGoals(showArchivedGoals)
      .then((goalData) => {
        if (active) setGoals(goalData)
      })
      .catch((err) => {
        if (active) showToast(errorMessage(err), 'error')
      })
    return () => {
      active = false
    }
  }, [reloadKey, showArchivedGoals, showToast])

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

  async function toggleGoalArchived(goal: SavingsGoal) {
    try {
      if (goal.isArchived) {
        await api.restoreSavingsGoal(goal.id)
        showToast('Meta reactivada.')
      } else {
        await api.archiveSavingsGoal(goal.id)
        showToast('Meta archivada.', 'info')
      }
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    }
  }

  const savingsAccountId = data?.account.id ?? ''

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Ahorro</h2>
          <p className="page-sub">Entradas y salidas de tu cuenta de ahorro y seguimiento de metas.</p>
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
          <section className="savings-hero">
            <div>
              <span className="muted">Saldo de ahorro</span>
              <strong className="savings-balance num">{formatMoney(data.balance)}</strong>
              {counterpartAccounts.length === 0 && (
                <p className="hint">
                  Para mover ahorro necesitas al menos una cuenta de efectivo o banco creada en Configuración.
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
          </section>

          <section className="ledger-panel">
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
                            <span className="num">{dateShort(movement.date)}</span>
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
                          <span className="num">{dateShort(movement.date)}</span>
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
          </section>

          <section className="ledger-panel">
            <div className="section-head">
              <div>
                <h3>Metas de ahorro</h3>
                <p className="muted">
                  Seguimiento de lo que asignas a cada meta. No mueve el saldo de la cuenta Ahorro.
                </p>
              </div>
              <div className="actions">
                <label className="inline-check">
                  <input
                    type="checkbox"
                    checked={showArchivedGoals}
                    onChange={(event) => setShowArchivedGoals(event.target.checked)}
                  />
                  <span>Ver archivadas</span>
                </label>
                <button type="button" onClick={() => setGoalForm({ mode: 'create' })}>
                  Nueva meta
                </button>
              </div>
            </div>
            {goals.length === 0 ? (
              <p className="empty">Todavía no tienes metas de ahorro.</p>
            ) : (
              <div className="goal-list">
                {goals.map((goal) => {
                  const ratio = goal.targetAmount > 0 ? goal.savedAmount / goal.targetAmount : 0
                  const done = goal.remaining <= 0
                  return (
                    <div key={goal.id} className={`goal-card${goal.isArchived ? ' archived' : ''}`}>
                      <div className="goal-head">
                        <div>
                          <strong>{goal.name}</strong>
                          {goal.isArchived && <span className="badge muted-badge">Archivada</span>}
                        </div>
                        <span className="muted num">
                          {formatMoney(goal.savedAmount)} de {formatMoney(goal.targetAmount)}
                        </span>
                      </div>
                      <div className="progress" aria-hidden="true">
                        <span
                          className="progress-fill"
                          style={{ width: `${Math.min(100, Math.max(0, ratio * 100))}%` }}
                        />
                      </div>
                      <div className="goal-foot">
                        <span className={`num ${done ? 'positive' : 'muted'}`}>
                          {done ? 'Meta cumplida' : `Faltan ${formatMoney(goal.remaining)}`}
                          {goal.targetDate ? ` · para ${dateShort(goal.targetDate)}` : ''}
                        </span>
                        <div className="tx-actions">
                          {!goal.isArchived && (
                            <button
                              type="button"
                              className="secondary small"
                              onClick={() => setGoalAmount({ kind: 'contribution', goal })}
                            >
                              Aportar
                            </button>
                          )}
                          {!goal.isArchived && (
                            <button
                              type="button"
                              className="secondary small"
                              onClick={() => setGoalAmount({ kind: 'withdrawal', goal })}
                              disabled={goal.savedAmount <= 0}
                            >
                              Retirar
                            </button>
                          )}
                          <button
                            type="button"
                            className="secondary small"
                            onClick={() => setGoalHistory(goal)}
                            disabled={goal.movements.length === 0}
                          >
                            Historial
                          </button>
                          <button
                            type="button"
                            className="secondary small"
                            onClick={() => setGoalForm({ mode: 'edit', goal })}
                          >
                            Editar
                          </button>
                          <button
                            type="button"
                            className="secondary small"
                            onClick={() => void toggleGoalArchived(goal)}
                          >
                            {goal.isArchived ? 'Reactivar' : 'Archivar'}
                          </button>
                        </div>
                      </div>
                    </div>
                  )
                })}
              </div>
            )}
          </section>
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

      {goalForm && (
        <GoalFormModal
          goal={goalForm.mode === 'edit' ? goalForm.goal : null}
          onClose={() => setGoalForm(null)}
          onSaved={() => {
            setGoalForm(null)
            showToast('Meta guardada.')
            reload()
          }}
        />
      )}

      {goalAmount && (
        <GoalAmountModal
          goal={goalAmount.goal}
          kind={goalAmount.kind}
          onClose={() => setGoalAmount(null)}
          onSaved={() => {
            setGoalAmount(null)
            showToast(goalAmount.kind === 'contribution' ? 'Aporte registrado.' : 'Retiro registrado.')
            reload()
          }}
        />
      )}

      {goalHistory && <GoalHistoryModal goal={goalHistory} onClose={() => setGoalHistory(null)} />}
    </section>
  )
}

function GoalFormModal({
  goal,
  onClose,
  onSaved,
}: {
  goal: SavingsGoal | null
  onClose: () => void
  onSaved: () => void
}) {
  const [name, setName] = useState(goal?.name ?? '')
  const [targetAmount, setTargetAmount] = useState(goal ? String(goal.targetAmount) : '')
  const [targetDate, setTargetDate] = useState(goal?.targetDate ?? '')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const trimmedName = name.trim()
    if (!trimmedName) {
      setError('El nombre es obligatorio.')
      return
    }
    const numeric = Number(targetAmount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setError('Ingresa un monto objetivo mayor que cero.')
      return
    }
    setBusy(true)
    try {
      const payload = {
        name: trimmedName,
        targetAmount: numeric,
        targetDate: targetDate || null,
      }
      if (goal) {
        await api.updateSavingsGoal(goal.id, payload)
      } else {
        await api.createSavingsGoal(payload)
      }
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={goal ? 'Editar meta' : 'Nueva meta de ahorro'} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field span-2">
            <span>Nombre</span>
            <input
              type="text"
              maxLength={80}
              placeholder="Ej. Viaje, Emergencias"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Monto objetivo (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0.01"
              step="0.01"
              placeholder="0.00"
              value={targetAmount}
              onChange={(event) => setTargetAmount(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Fecha objetivo (opcional)</span>
            <input
              type="date"
              value={targetDate}
              onChange={(event) => setTargetDate(event.target.value)}
            />
          </label>
        </div>
        <p className="hint">Es un seguimiento de asignación: no mueve el saldo de la cuenta Ahorro.</p>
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
            {busy ? 'Guardando…' : 'Guardar meta'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function GoalAmountModal({
  goal,
  kind,
  onClose,
  onSaved,
}: {
  goal: SavingsGoal
  kind: 'contribution' | 'withdrawal'
  onClose: () => void
  onSaved: () => void
}) {
  const [amount, setAmount] = useState('')
  const [date, setDate] = useState(() => todayIso())
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const numeric = Number(amount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setError('Ingresa un monto mayor que cero.')
      return
    }
    if (kind === 'withdrawal' && numeric > goal.savedAmount) {
      setError('No puedes retirar más de lo ahorrado en la meta.')
      return
    }
    setBusy(true)
    try {
      const payload = { amount: numeric, date: date || undefined, note: note.trim() || undefined }
      if (kind === 'contribution') {
        await api.contributeToGoal(goal.id, payload)
      } else {
        await api.withdrawFromGoal(goal.id, payload)
      }
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal
      title={`${kind === 'contribution' ? 'Aportar a' : 'Retirar de'} ${goal.name}`}
      onClose={onClose}
    >
      <p className="muted">
        Ahorrado actual: {formatMoney(goal.savedAmount)} de {formatMoney(goal.targetAmount)}.
      </p>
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
            <span>Fecha</span>
            <input type="date" value={date} onChange={(event) => setDate(event.target.value)} />
          </label>
          <label className="field span-2">
            <span>Nota (opcional)</span>
            <input
              type="text"
              maxLength={500}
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
        <div className="actions end">
          <button type="button" className="secondary" onClick={onClose} disabled={busy}>
            Cancelar
          </button>
          <button type="submit" disabled={busy}>
            {busy ? 'Guardando…' : kind === 'contribution' ? 'Registrar aporte' : 'Registrar retiro'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function GoalHistoryModal({ goal, onClose }: { goal: SavingsGoal; onClose: () => void }) {
  return (
    <Modal title={`Historial · ${goal.name}`} onClose={onClose}>
      {goal.movements.length === 0 ? (
        <p className="empty">Sin movimientos.</p>
      ) : (
        <ul className="tx-list">
          {goal.movements.map((movement) => {
            const incoming = movement.type === 'contribution'
            return (
              <li key={movement.id} className="tx-row compact">
                <span className={`tx-dot tx-${incoming ? 'income' : 'expense'}`} aria-hidden="true" />
                <div className="tx-main">
                  <div className="tx-title">{incoming ? 'Aporte' : 'Retiro'}</div>
                  <div className="tx-sub muted">
                    <span className="num">{dateShort(movement.date)}</span>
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
    </Modal>
  )
}
