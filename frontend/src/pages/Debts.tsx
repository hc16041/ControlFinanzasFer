import { useCallback, useEffect, useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type Debt,
  type DebtAdjustment,
  type DebtAnalysis,
  type DebtKind,
  type DebtPayment,
  type DebtPaymentResult,
} from '../api/client'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'
import { dateLong, dateShort, formatMoney, todayIso } from '../lib/format'

const KIND_LABELS: Record<DebtKind, string> = {
  normal: 'Deuda normal',
  card: 'Tarjeta de crédito',
  extrafinanciamiento: 'Extrafinanciamiento',
}

type DebtModalState = { mode: 'create' } | { mode: 'edit'; debt: Debt } | null
type PaymentModalState = { debt: Debt; payment?: DebtPayment } | null
type PendingDeleteState = { debt: Debt; payment: DebtPayment } | null
type AdjustmentModalState = { debt: Debt } | null
type PendingDeleteAdjustmentState = { debt: Debt; adjustment: DebtAdjustment } | null

function formatRate(rate: number | null): string {
  if (rate === null) return 'Tasa pendiente'
  return `${rate.toLocaleString('es-ES', { maximumFractionDigits: 2 })}% anual`
}

export function Debts() {
  const { showToast } = useToast()
  const [debts, setDebts] = useState<Debt[]>([])
  const [analysis, setAnalysis] = useState<DebtAnalysis | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [extraInput, setExtraInput] = useState('0')
  const [extraApplied, setExtraApplied] = useState(0)
  const [importing, setImporting] = useState(false)
  const [debtModal, setDebtModal] = useState<DebtModalState>(null)
  const [paymentModal, setPaymentModal] = useState<PaymentModalState>(null)
  const [deletingPayment, setDeletingPayment] = useState<PendingDeleteState>(null)
  const [adjustmentModal, setAdjustmentModal] = useState<AdjustmentModalState>(null)
  const [deletingAdjustment, setDeletingAdjustment] = useState<PendingDeleteAdjustmentState>(null)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([api.getDebts(true), api.getDebtAnalysis(extraApplied)])
      .then(([debtData, analysisData]) => {
        if (!active) return
        setDebts(debtData)
        setAnalysis(analysisData)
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
  }, [reloadKey, extraApplied])

  function applySimulation(event: FormEvent) {
    event.preventDefault()
    const numeric = Number(extraInput)
    if (!Number.isFinite(numeric) || numeric < 0) {
      showToast('Ingresa un pago extra válido.', 'error')
      return
    }
    setExtraApplied(Math.round(numeric * 100) / 100)
    reload()
  }

  async function handleImport() {
    setImporting(true)
    try {
      const result = await api.importCardsToDebts()
      showToast(
        result.imported > 0
          ? `Se importaron ${result.imported} tarjeta${result.imported === 1 ? '' : 's'}.`
          : 'No hay tarjetas nuevas por importar.',
        result.imported > 0 ? 'success' : 'info',
      )
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    } finally {
      setImporting(false)
    }
  }

  async function toggleArchived(debt: Debt) {
    try {
      if (debt.isArchived) {
        await api.restoreDebt(debt.id)
        showToast('Deuda reactivada.')
      } else {
        await api.archiveDebt(debt.id)
        showToast('Deuda archivada.', 'info')
      }
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    }
  }

  async function confirmDeletePayment() {
    if (!deletingPayment) return
    await api.deleteDebtPayment(deletingPayment.debt.id, deletingPayment.payment.id)
    showToast('Pago adicional eliminado.')
    setDeletingPayment(null)
    reload()
  }

  async function confirmDeleteAdjustment() {
    if (!deletingAdjustment) return
    await api.deleteDebtAdjustment(deletingAdjustment.debt.id, deletingAdjustment.adjustment.id)
    showToast('Ajuste eliminado.')
    setDeletingAdjustment(null)
    reload()
  }

  const activeDebts = debts.filter((debt) => !debt.isArchived)
  const archivedDebts = debts.filter((debt) => debt.isArchived)
  const snowballDebts = activeDebts.filter((debt) => debt.kind !== 'card')
  const cardDebts = activeDebts.filter((debt) => debt.kind === 'card')
  const activeSnowballCount = snowballDebts.length
  const activeCardCount = cardDebts.length

  function renderDebtItem(debt: Debt) {
    const isCard = debt.kind === 'card'
    return (
      <article key={debt.id} className={`debt-item${debt.isArchived ? ' archived' : ''}`}>
        <div className="debt-head">
          <div>
            <div className="settings-title">
              <strong>{debt.name}</strong>
              <span className="badge">{KIND_LABELS[debt.kind]}</span>
              {debt.annualRate === null && <span className="badge warning">Tasa pendiente</span>}
              {debt.isArchived && <span className="badge muted-badge">Archivada</span>}
            </div>
            <div className="settings-sub muted num">
              {formatRate(debt.annualRate)} · día de pago {debt.dueDay} · saldo base{' '}
              {formatMoney(debt.balance)} al {dateShort(debt.balanceDate)}
              {debt.accountName ? ` · ${debt.accountName}` : ''}
            </div>
          </div>
          <div className="debt-total">
            <span className="muted">Saldo total</span>
            <strong className="num">{formatMoney(debt.totalBalance)}</strong>
          </div>
        </div>

        <div className="debt-breakdown num">
          <span>
            Capital
            <strong>{formatMoney(debt.capitalBalance)}</strong>
          </span>
          <span>
            Interés acumulado
            <strong>{formatMoney(debt.accruedInterest)}</strong>
          </span>
          <span>
            Pago mensual
            <strong>{debt.monthlyPayment > 0 ? formatMoney(debt.monthlyPayment) : 'Sin configurar'}</strong>
          </span>
        </div>

        {!isCard && (debt.adjustments ?? []).length > 0 && (
          <ul className="debt-payments">
            {(debt.adjustments ?? []).map((adjustment) => (
              <li key={adjustment.id} className="debt-payment-row">
                <div className="settings-main">
                  <div className="settings-title">
                    <strong>Ajuste de saldo</strong>
                    <span className="muted small num">{dateShort(adjustment.date)}</span>
                    {adjustment.note && <span className="muted small">· {adjustment.note}</span>}
                  </div>
                  <div className="settings-sub muted num">
                    Antes: capital {formatMoney(adjustment.previousCapital)} · interés{' '}
                    {formatMoney(adjustment.previousAccruedInterest)} → Ahora: capital{' '}
                    {formatMoney(adjustment.newCapital)} · interés {formatMoney(adjustment.newAccruedInterest)}
                  </div>
                </div>
                {!debt.isArchived && (
                  <div className="tx-actions">
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setDeletingAdjustment({ debt, adjustment })}
                    >
                      Eliminar
                    </button>
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}

        {!isCard && debt.payments.length > 0 && (
          <ul className="debt-payments">
            {debt.payments.map((payment) => (
              <li key={payment.id} className="debt-payment-row">
                <div className="settings-main">
                  <div className="settings-title">
                    <strong className="num">{formatMoney(payment.amount)}</strong>
                    <span className="muted small num">{dateShort(payment.date)}</span>
                    {payment.movementId && <span className="badge">Calendario</span>}
                    {payment.note && <span className="muted small">· {payment.note}</span>}
                  </div>
                  <div className="settings-sub muted num">
                    Interés {formatMoney(payment.interestApplied)} · Capital{' '}
                    {formatMoney(payment.capitalApplied)} · Saldo {formatMoney(payment.capitalAfter)}
                  </div>
                </div>
                {!debt.isArchived && !payment.movementId && (
                  <div className="tx-actions">
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setPaymentModal({ debt, payment })}
                    >
                      Editar pago
                    </button>
                    <button
                      type="button"
                      className="secondary small"
                      onClick={() => setDeletingPayment({ debt, payment })}
                    >
                      Eliminar
                    </button>
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}

        <div className="tx-actions debt-actions">
          {!isCard && !debt.isArchived && (
            <>
              <button type="button" onClick={() => setPaymentModal({ debt })}>
                Pago adicional
              </button>
              <button
                type="button"
                className="secondary small"
                onClick={() => setAdjustmentModal({ debt })}
              >
                Ajustar saldo
              </button>
            </>
          )}
          <button
            type="button"
            className="secondary small"
            onClick={() => setDebtModal({ mode: 'edit', debt })}
          >
            Editar
          </button>
          <button
            type="button"
            className="secondary small"
            onClick={() => void toggleArchived(debt)}
          >
            {debt.isArchived ? 'Reactivar' : 'Archivar'}
          </button>
        </div>
      </article>
    )
  }

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Deudas</h2>
          <p className="page-sub">
            Análisis bola de nieve y control de pagos adicionales con recálculo de intereses.
          </p>
        </div>
        <div className="page-head-actions">
          <button type="button" className="secondary" onClick={() => void handleImport()} disabled={importing}>
            {importing ? 'Importando…' : 'Importar tarjetas'}
          </button>
          <button type="button" onClick={() => setDebtModal({ mode: 'create' })}>
            Nueva deuda
          </button>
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

      {loading && !analysis ? (
        <p className="muted">Cargando deudas…</p>
      ) : analysis ? (
        <>
          <section className="ledger-panel debt-analysis-panel">
            <div className="section-head debt-analysis-head">
              <div>
                <h3>Análisis bola de nieve</h3>
                <p className="muted">
                  Solo deudas normales y extrafinanciamientos, de menor a mayor saldo. El pago extra va a la primera y rota al liquidarla; las tarjetas se manejan con ruleteo.
                </p>
              </div>
              <form className="debt-simulator" onSubmit={applySimulation}>
                <label className="field">
                  <span>Pago extra mensual (US$)</span>
                  <input
                    type="number"
                    inputMode="decimal"
                    min="0"
                    step="0.01"
                    placeholder="0.00"
                    value={extraInput}
                    onChange={(event) => setExtraInput(event.target.value)}
                  />
                </label>
                <button type="submit" className="secondary">
                  Recalcular
                </button>
              </form>
            </div>

            <div className="metrics metrics-four">
              <div className="metric">
                <span>Saldo en bola de nieve</span>
                <strong className="num">{formatMoney(analysis.totalBalance)}</strong>
              </div>
              <div className="metric">
                <span>Pago mensual base</span>
                <strong className="num">{formatMoney(analysis.totalMonthlyPayment)}</strong>
              </div>
              <div className="metric">
                <span>{analysis.extraMonthly > 0 ? 'Meses con extra' : 'Meses estimados'}</span>
                <strong className="num">
                  {analysis.projection.nonAmortizing
                    ? 'No liquida'
                    : `${analysis.projection.months} mes${analysis.projection.months === 1 ? '' : 'es'}`}
                </strong>
              </div>
              <div className="metric">
                <span>Interés proyectado</span>
                <strong className="num">{formatMoney(analysis.projection.totalInterest)}</strong>
              </div>
            </div>

            {analysis.snowball.length > 0 && (
              <p className="hint num">
                {analysis.projection.nonAmortizing
                  ? 'Con los pagos mensuales actuales la deuda no se liquida (cuota sin configurar o insuficiente para cubrir intereses). Ajusta la cuota o agrega un pago extra mensual.'
                  : analysis.projection.payoffDate
                    ? `Liquidarías en ${analysis.projection.months} mes${analysis.projection.months === 1 ? '' : 'es'} (${dateLong(analysis.projection.payoffDate)}) pagando ${formatMoney(analysis.projection.totalInterest)} de intereses.`
                    : ''}
                {analysis.extraMonthly > 0 &&
                !analysis.baseline.nonAmortizing &&
                analysis.baseline.payoffDate
                  ? ` Sin el extra: ${analysis.baseline.months} meses y ${formatMoney(analysis.baseline.totalInterest)} de intereses.`
                  : ''}
              </p>
            )}
            {analysis.snowball.some((item) => item.annualRate === null) && (
              <p className="hint">
                Hay deudas con tasa anual pendiente; se calculan al 0% hasta que la configures en Editar.
              </p>
            )}

            {analysis.snowball.length === 0 ? (
              <p className="empty">
                La bola de nieve solo incluye deudas normales y extrafinanciamientos. Agrega una deuda o extrafinanciamiento para calcularla; tus tarjetas quedan en la sección de ruleteo.
              </p>
            ) : (
              <ul className="settings-list debt-snowball-list">
                {analysis.snowball.map((item) => (
                  <li key={item.id} className="settings-row">
                    <span className="debt-rank num" aria-label={`Orden ${item.rank}`}>
                      {item.rank}
                    </span>
                    <div className="settings-main">
                      <div className="settings-title">
                        <strong>{item.name}</strong>
                        <span className="badge">{KIND_LABELS[item.kind]}</span>
                        {item.annualRate === null && <span className="badge warning">Tasa pendiente</span>}
                      </div>
                      <div className="settings-sub muted num">
                        {formatMoney(item.totalBalance)} · {formatRate(item.annualRate)} · pago{' '}
                        {item.monthlyPayment > 0 ? formatMoney(item.monthlyPayment) : 'sin configurar'} · día{' '}
                        {item.dueDay}
                        {item.payoffDate ? ` · liquidación ${dateShort(item.payoffDate)}` : ''}
                      </div>
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="ledger-panel">
            <div className="list-head">
              <h3>Deudas en bola de nieve</h3>
              <span className="muted">
                {activeSnowballCount} activa{activeSnowballCount === 1 ? '' : 's'}
              </span>
            </div>
            {snowballDebts.length === 0 ? (
              <p className="empty">
                Sin deudas normales ni extrafinanciamientos registrados. Crea una deuda para controlar su tasa,
                saldo y pagos adicionales; las tarjetas quedan aparte para ruleteo.
              </p>
            ) : (
              <div className="debt-list">{snowballDebts.map(renderDebtItem)}</div>
            )}
          </section>

          {cardDebts.length > 0 && (
            <section className="ledger-panel">
              <div className="list-head">
                <h3>Tarjetas de crédito (ruleteo)</h3>
                <span className="muted">
                  {activeCardCount} activa{activeCardCount === 1 ? '' : 's'}
                </span>
              </div>
              <p className="hint">
                Las tarjetas no entran en la bola de nieve: las manejás moviendo dinero entre ellas. Su saldo,
                límite, disponible y fechas se controlan en Tarjetas; acá quedan como registro editable.
              </p>
              <div className="debt-list">{cardDebts.map(renderDebtItem)}</div>
            </section>
          )}

          {archivedDebts.length > 0 && (
            <details className="ledger-panel rules-panel">
              <summary className="rules-summary">
                <h3>Deudas archivadas</h3>
                <span className="muted">
                  {archivedDebts.length} archivada{archivedDebts.length === 1 ? '' : 's'}
                </span>
              </summary>
              <div className="rules-body">
                <div className="debt-list">{archivedDebts.map(renderDebtItem)}</div>
              </div>
            </details>
          )}

          <details className="ledger-panel rules-panel debt-legal">
            <summary className="rules-summary">
              <h3>Cómo se calcula</h3>
              <span className="muted">Ley salvadoreña</span>
            </summary>
            <div className="rules-body">
              <ul className="debt-legal-list">
                <li>
                  <strong>Interés simple diario:</strong> capital × tasa anual ÷ 365 (o 366 en año bisiesto) ×
                  días transcurridos; no se capitalizan intereses ni se calcula interés sobre comisiones y
                  recargos (Ley del Sistema de Tarjetas de Crédito arts. 17, 18 lit. c y 22; Ley de Protección al
                  Consumidor art. 12).
                </li>
                <li>
                  <strong>Forma de abono:</strong> cada pago se imputa primero a intereses y luego a capital
                  (Ley del Sistema de Tarjetas de Crédito art. 18). Los pagos adicionales reducen capital sin
                  penalidad por prepago (Ley Contra la Usura art. 13-B).
                </li>
                <li>
                  <strong>Extrafinanciamiento:</strong> su saldo y cuota van separados de las operaciones
                  normales de la tarjeta (Ley del Sistema de Tarjetas de Crédito art. 18 lit. d); por eso se
                  controla como una deuda aparte con su propia tasa.
                </li>
                <li>
                  <strong>Tarjetas y ruleteo:</strong> las tarjetas de crédito no se incluyen en la proyección
                  bola de nieve; su control de límite, disponible, fechas y pagos se lleva en Tarjetas.
                </li>
                <li>
                  Los recargos por mora no se incluyen en este cálculo. Es una estimación referencial sobre el
                  saldo, tasa y fechas registrados; verificá contra tu estado de cuenta.
                </li>
              </ul>
            </div>
          </details>
        </>
      ) : null}

      {debtModal && (
        <DebtFormModal
          debt={debtModal.mode === 'edit' ? debtModal.debt : null}
          onClose={() => setDebtModal(null)}
          onSaved={() => {
            setDebtModal(null)
            showToast('Deuda guardada.')
            reload()
          }}
        />
      )}

      {paymentModal && (
        <DebtPaymentModal
          debt={paymentModal.debt}
          payment={paymentModal.payment ?? null}
          onClose={() => setPaymentModal(null)}
          onSaved={(result) => {
            setPaymentModal(null)
            showToast(
              `Pago aplicado: ${formatMoney(result.payment.interestApplied)} a intereses y ${formatMoney(result.payment.capitalApplied)} a capital.`,
            )
            reload()
          }}
        />
      )}

      {deletingPayment && (
        <ConfirmDialog
          title="¿Eliminar pago adicional?"
          message={`Se eliminará el pago de ${formatMoney(deletingPayment.payment.amount)} del ${dateLong(deletingPayment.payment.date)} y se recalculará la deuda.`}
          onCancel={() => setDeletingPayment(null)}
          onConfirm={confirmDeletePayment}
        />
      )}

      {adjustmentModal && (
        <DebtAdjustmentModal
          debt={adjustmentModal.debt}
          onClose={() => setAdjustmentModal(null)}
          onSaved={() => {
            setAdjustmentModal(null)
            showToast('Ajuste de saldo registrado.')
            reload()
          }}
        />
      )}

      {deletingAdjustment && (
        <ConfirmDialog
          title="¿Eliminar ajuste de saldo?"
          message={`Se eliminará el ajuste del ${dateLong(deletingAdjustment.adjustment.date)} y se recalculará la deuda con los pagos registrados.`}
          onCancel={() => setDeletingAdjustment(null)}
          onConfirm={confirmDeleteAdjustment}
        />
      )}
    </section>
  )
}

function DebtFormModal({
  debt,
  onClose,
  onSaved,
}: {
  debt: Debt | null
  onClose: () => void
  onSaved: () => void
}) {
  const today = todayIso()
  const [name, setName] = useState(debt?.name ?? '')
  const [kind, setKind] = useState<DebtKind>(debt?.kind ?? 'normal')
  const [annualRate, setAnnualRate] = useState(debt?.annualRate != null ? String(debt.annualRate) : '')
  const [balance, setBalance] = useState(debt ? String(debt.balance) : '')
  const [balanceDate, setBalanceDate] = useState(debt?.balanceDate ?? today)
  const [monthlyPayment, setMonthlyPayment] = useState(debt ? String(debt.monthlyPayment) : '')
  const [dueDay, setDueDay] = useState(debt ? String(debt.dueDay) : String(Number(today.slice(8, 10))))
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
    let rateValue: number | null = null
    if (annualRate.trim() !== '') {
      rateValue = Number(annualRate)
      if (!Number.isFinite(rateValue) || rateValue < 0 || rateValue > 1000) {
        setError('La tasa anual debe estar entre 0 y 1000.')
        return
      }
    }
    const numericBalance = Number(balance)
    if (!Number.isFinite(numericBalance) || numericBalance <= 0) {
      setError('Ingresa un saldo de capital mayor que cero.')
      return
    }
    if (!balanceDate) {
      setError('La fecha del saldo es obligatoria.')
      return
    }
    if (balanceDate > today) {
      setError('La fecha del saldo no puede ser futura.')
      return
    }
    const paymentValue = monthlyPayment.trim() === '' ? 0 : Number(monthlyPayment)
    if (!Number.isFinite(paymentValue) || paymentValue < 0) {
      setError('El pago mensual no puede ser negativo.')
      return
    }
    const day = Number(dueDay)
    if (!Number.isInteger(day) || day < 1 || day > 31) {
      setError('El día de pago debe estar entre 1 y 31.')
      return
    }

    setBusy(true)
    try {
      const payload = {
        name: trimmedName,
        kind,
        annualRate: rateValue,
        balance: numericBalance,
        balanceDate,
        monthlyPayment: paymentValue,
        dueDay: day,
      }
      if (debt) {
        await api.updateDebt(debt.id, payload)
      } else {
        await api.createDebt(payload)
      }
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={debt ? 'Editar deuda' : 'Nueva deuda'} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>Nombre</span>
            <input
              type="text"
              maxLength={80}
              placeholder="Ej. BAC Préstamo"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Tipo</span>
            <select value={kind} onChange={(event) => setKind(event.target.value as DebtKind)}>
              <option value="normal">Deuda normal</option>
              <option value="card">Tarjeta de crédito</option>
              <option value="extrafinanciamiento">Extrafinanciamiento</option>
            </select>
          </label>
          <label className="field">
            <span>Tasa anual (%)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0"
              step="0.01"
              placeholder="Ej. 36.50"
              value={annualRate}
              onChange={(event) => setAnnualRate(event.target.value)}
            />
          </label>
          <label className="field">
            <span>Saldo de capital (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0.01"
              step="0.01"
              placeholder="0.00"
              value={balance}
              onChange={(event) => setBalance(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Fecha del saldo / corte</span>
            <input
              type="date"
              value={balanceDate}
              onChange={(event) => setBalanceDate(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Pago mensual / cuota (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0"
              step="0.01"
              placeholder="0.00"
              value={monthlyPayment}
              onChange={(event) => setMonthlyPayment(event.target.value)}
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
              value={dueDay}
              onChange={(event) => setDueDay(event.target.value)}
              required
            />
          </label>
          <p className="hint span-2">
            {kind === 'extrafinanciamiento'
              ? 'El extrafinanciamiento se controla separado del saldo normal de la tarjeta, con su propia tasa y cuota.'
              : kind === 'card'
                ? 'Las tarjetas no entran en la bola de nieve; se manejan con ruleteo en Tarjetas y los extrafinanciamientos van como deudas aparte.'
                : 'Préstamo o crédito de cuota fija. La tasa vacía queda pendiente y se calcula al 0% hasta configurarla.'}
          </p>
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
            {busy ? 'Guardando…' : 'Guardar deuda'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function DebtAdjustmentModal({
  debt,
  onClose,
  onSaved,
}: {
  debt: Debt
  onClose: () => void
  onSaved: () => void
}) {
  const today = todayIso()
  const [date, setDate] = useState(today)
  const [newCapital, setNewCapital] = useState(String(Math.round(debt.capitalBalance * 100) / 100))
  const [newAccruedInterest, setNewAccruedInterest] = useState(
    String(Math.round(debt.accruedInterest * 100) / 100),
  )
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const capitalNumber = Number(newCapital)
  const accruedNumber = Number(newAccruedInterest)
  const totalPreview =
    Number.isFinite(capitalNumber) && Number.isFinite(accruedNumber) ? capitalNumber + accruedNumber : null

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    if (!date) {
      setError('La fecha es obligatoria.')
      return
    }
    if (date > today) {
      setError('La fecha del ajuste no puede ser futura.')
      return
    }
    if (date < debt.balanceDate) {
      setError('La fecha del ajuste no puede ser anterior a la fecha del saldo.')
      return
    }
    if (!Number.isFinite(capitalNumber) || capitalNumber < 0) {
      setError('Ingresa el capital real (0 o mayor).')
      return
    }
    if (!Number.isFinite(accruedNumber) || accruedNumber < 0) {
      setError('Ingresa el interés acumulado real (0 o mayor).')
      return
    }
    setBusy(true)
    try {
      await api.addDebtAdjustment(debt.id, {
        date,
        newCapital: capitalNumber,
        newAccruedInterest: accruedNumber,
        note: note.trim() || undefined,
      })
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={`Ajustar saldo · ${debt.name}`} onClose={onClose}>
      <p className="muted num">
        Calculado hoy: capital {formatMoney(debt.capitalBalance)} · interés acumulado{' '}
        {formatMoney(debt.accruedInterest)} · total {formatMoney(debt.totalBalance)}
      </p>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>Fecha del ajuste</span>
            <input
              type="date"
              value={date}
              min={debt.balanceDate}
              max={today}
              onChange={(event) => setDate(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Capital real (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0"
              step="0.01"
              value={newCapital}
              onChange={(event) => setNewCapital(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Interés acumulado real (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0"
              step="0.01"
              value={newAccruedInterest}
              onChange={(event) => setNewAccruedInterest(event.target.value)}
              required
            />
          </label>
          <label className="field span-2">
            <span>Nota (opcional)</span>
            <input
              type="text"
              maxLength={500}
              placeholder="Ej. saldo según estado de cuenta BAC"
              value={note}
              onChange={(event) => setNote(event.target.value)}
            />
          </label>
          {totalPreview !== null && (
            <p className="hint span-2 num">Saldo total real resultante: {formatMoney(totalPreview)}.</p>
          )}
          <p className="hint span-2">
            El ajuste fija el capital e interés acumulado reales a esa fecha y recalcula los pagos e intereses
            posteriores. Conserva el historial anterior y se puede eliminar.
          </p>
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
            {busy ? 'Guardando…' : 'Guardar ajuste'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function DebtPaymentModal({
  debt,
  payment,
  onClose,
  onSaved,
}: {
  debt: Debt
  payment: DebtPayment | null
  onClose: () => void
  onSaved: (result: DebtPaymentResult) => void
}) {
  const today = todayIso()
  const [amount, setAmount] = useState(payment ? String(payment.amount) : '')
  const [date, setDate] = useState(payment?.date ?? today)
  const [note, setNote] = useState(payment?.note ?? '')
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
    if (!date) {
      setError('La fecha es obligatoria.')
      return
    }
    setBusy(true)
    try {
      const payload = { amount: numeric, date, note: note.trim() || undefined }
      const result = payment
        ? await api.updateDebtPayment(debt.id, payment.id, payload)
        : await api.addDebtPayment(debt.id, payload)
      onSaved(result)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal
      title={`${payment ? 'Editar pago' : 'Pago adicional'} · ${debt.name}`}
      onClose={onClose}
    >
      <p className="muted num">
        Saldo total {formatMoney(debt.totalBalance)} · capital {formatMoney(debt.capitalBalance)} · interés
        acumulado {formatMoney(debt.accruedInterest)}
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
            <span>Fecha del pago</span>
            <input
              type="date"
              value={date}
              min={debt.balanceDate}
              max={today}
              onChange={(event) => setDate(event.target.value)}
              required
            />
          </label>
          <label className="field span-2">
            <span>Nota (opcional)</span>
            <input
              type="text"
              maxLength={500}
              placeholder="Ej. abono extra de diciembre"
              value={note}
              onChange={(event) => setNote(event.target.value)}
            />
          </label>
          <p className="hint span-2">
            Interés simple diario sobre capital (365/366) y el pago se imputa primero a intereses y luego a
            capital, sin penalidad por prepago. La fecha debe estar entre la fecha del saldo y hoy.
          </p>
          {debt.kind === 'extrafinanciamiento' && (
            <p className="hint span-2">
              Este extrafinanciamiento se controla separado del saldo normal de la tarjeta.
            </p>
          )}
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
            {busy ? 'Guardando…' : payment ? 'Guardar pago' : 'Aplicar pago'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
