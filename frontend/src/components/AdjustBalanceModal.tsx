import { useState, type FormEvent } from 'react'
import { api, errorMessage, type Account, type AdjustmentResult } from '../api/client'
import { formatMoney, todayIso } from '../lib/format'
import { Modal } from './Modal'

interface AdjustBalanceModalProps {
  account: Account
  onClose: () => void
  onSaved: (result: AdjustmentResult) => void
}

export function AdjustBalanceModal({ account, onClose, onSaved }: AdjustBalanceModalProps) {
  const isCard = account.type === 'card'
  const currentValue = isCard ? account.debt ?? 0 : account.balance
  const [value, setValue] = useState(String(currentValue))
  const [date, setDate] = useState(todayIso())
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const numeric = Number(value)
    if (!Number.isFinite(numeric)) {
      setError('Ingresa un monto válido.')
      return
    }
    if (isCard && numeric < 0) {
      setError('La deuda real no puede ser negativa.')
      return
    }
    if (!date) {
      setError('La fecha es obligatoria.')
      return
    }

    setBusy(true)
    try {
      const result = await api.adjustAccount(account.id, {
        actualBalance: numeric,
        date,
        note: note.trim() || undefined,
      })
      onSaved(result)
      onClose()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={`Ajustar ${isCard ? 'deuda' : 'saldo'} · ${account.name}`} onClose={onClose}>
      <p className="muted">
        Valor calculado actual: <strong>{formatMoney(currentValue)}</strong>. Se registrará un movimiento
        de ajuste por la diferencia.
      </p>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>{isCard ? 'Deuda real (US$)' : 'Saldo real (US$)'}</span>
            <input
              type="number"
              inputMode="decimal"
              step="0.01"
              min={isCard ? 0 : undefined}
              value={value}
              onChange={(event) => setValue(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Fecha</span>
            <input type="date" value={date} onChange={(event) => setDate(event.target.value)} required />
          </label>
          <label className="field span-2">
            <span>Nota (opcional)</span>
            <input
              type="text"
              maxLength={500}
              placeholder="Ajuste manual"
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
            {busy ? 'Ajustando…' : 'Guardar ajuste'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
