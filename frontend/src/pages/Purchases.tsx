import { useCallback, useEffect, useMemo, useState } from 'react'
import {
  api,
  errorMessage,
  type CardPurchase,
  type PurchaseList,
} from '../api/client'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { useToast } from '../components/Toast'
import {
  CARD_CATALOG,
  PURCHASE_CATEGORIES,
  capStateFromApi,
  getGoldenDayInfo,
  recommendPurchase,
  type PurchaseCategory,
} from '../lib/cardOptimizer'
import { dateShort, formatMoney, formatMonth, monthKey, todayIso } from '../lib/format'

const CATEGORY_LABELS: Record<string, string> = Object.fromEntries(
  PURCHASE_CATEGORIES.map((category) => [category.value, category.label]),
)

const CAP_DESCRIPTIONS: Record<string, string> = {
  niu: '5% en compras ≥ $10',
  bac: '5% súper / 3% gas y servicios con cargo automático',
  emma: '2% general',
}

export function Purchases() {
  const { showToast } = useToast()
  const [month] = useState(() => monthKey())
  const [today] = useState(() => todayIso())
  const [data, setData] = useState<PurchaseList | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  const [category, setCategory] = useState<PurchaseCategory>('online')
  const [amount, setAmount] = useState('')
  const [date, setDate] = useState(today)
  const [isAutoCharge, setIsAutoCharge] = useState(false)
  const [saving, setSaving] = useState(false)
  const [deleting, setDeleting] = useState<CardPurchase | null>(null)
  const [resetOpen, setResetOpen] = useState(false)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    api
      .getPurchases(month)
      .then((result) => {
        if (active) setData(result)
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
  }, [month, reloadKey])

  const golden = useMemo(() => getGoldenDayInfo(today), [today])
  const capState = useMemo(() => capStateFromApi(data?.caps), [data?.caps])

  const parsedAmount = useMemo(() => {
    const numeric = Number(amount.replace(',', '.'))
    return Number.isFinite(numeric) && numeric > 0 ? numeric : 0
  }, [amount])

  const effectiveDate = date || today
  const recommendation = useMemo(() => {
    if (parsedAmount <= 0) return null
    return recommendPurchase({
      category,
      amount: parsedAmount,
      date: effectiveDate,
      isAutoCharge,
      caps: capState,
    })
  }, [category, parsedAmount, effectiveDate, isAutoCharge, capState])

  async function registerPurchase() {
    if (!recommendation || parsedAmount <= 0) return
    setSaving(true)
    try {
      await api.registerPurchase({
        cardId: recommendation.primary.cardId,
        category,
        amount: parsedAmount,
        returnRate: recommendation.primary.returnRate,
        savings: recommendation.primary.savings,
        countsTowardCap: recommendation.primary.countsTowardCap,
        date: effectiveDate,
        note: recommendation.primary.note || null,
      })
      showToast('Compra registrada.')
      setAmount('')
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    } finally {
      setSaving(false)
    }
  }

  async function confirmDelete() {
    if (!deleting) return
    await api.deletePurchase(deleting.id)
    setDeleting(null)
    showToast('Compra eliminada.', 'info')
    reload()
  }

  async function confirmReset() {
    await api.resetPurchasesMonth(month)
    setResetOpen(false)
    showToast('Mes reiniciado.', 'info')
    reload()
  }

  const purchases = data?.purchases ?? []
  const caps = data?.caps ?? []

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Compras</h2>
          <p className="page-sub">
            Elegí con qué tarjeta pagar según la categoría, el monto y la fecha. También llevás el
            control de tus topes mensuales de cashback.
          </p>
        </div>
        <div className="page-head-actions">
          <span className="badge">{formatMonth(month)}</span>
          <button
            type="button"
            className="secondary small"
            onClick={() => setResetOpen(true)}
            disabled={purchases.length === 0}
          >
            Reiniciar mes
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

      <section
        className={`golden-banner${golden.active ? ' active' : ''}`}
        aria-label="Días de Oro"
      >
        <div className="golden-banner-head">
          <span className="eyebrow">Calendario de promociones</span>
          <h3>Días de Oro</h3>
        </div>
        {golden.active ? (
          <>
            <p className="golden-lead">Hoy es día {golden.day}: promociones activas.</p>
            <ul className="golden-promos">
              {golden.promos.map((promo) => (
                <li key={promo.cardName}>
                  <strong>{promo.cardName}</strong> · {promo.description}
                </li>
              ))}
            </ul>
          </>
        ) : (
          <p className="golden-lead">
            {golden.daysUntilNext === 1
              ? 'Falta 1 día'
              : `Faltan ${golden.daysUntilNext} días`}{' '}
            para el próximo día {golden.nextDay} de Días de Oro.
          </p>
        )}
      </section>

      <div className="purchases-grid">
        <section className="card" aria-label="Recomendador rápido">
          <div className="section-head">
            <div>
              <span className="eyebrow">Asistente de decisión</span>
              <h3>Recomendador rápido</h3>
            </div>
          </div>
          <div className="form-grid">
            <label className="field span-2">
              <span>Categoría</span>
              <select
                value={category}
                onChange={(event) => setCategory(event.target.value as PurchaseCategory)}
              >
                {PURCHASE_CATEGORIES.map((item) => (
                  <option key={item.value} value={item.value}>
                    {item.label}
                  </option>
                ))}
              </select>
            </label>
            <label className="field">
              <span>Monto (US$)</span>
              <input
                type="number"
                inputMode="decimal"
                min="0"
                step="0.01"
                placeholder="0.00"
                value={amount}
                onChange={(event) => setAmount(event.target.value)}
              />
            </label>
            <label className="field">
              <span>Fecha</span>
              <input type="date" value={date} onChange={(event) => setDate(event.target.value)} />
            </label>
            {category === 'servicios' && (
              <label className="inline-check span-2">
                <input
                  type="checkbox"
                  checked={isAutoCharge}
                  onChange={(event) => setIsAutoCharge(event.target.checked)}
                />
                <span>¿Es pago en cargo automático?</span>
              </label>
            )}
          </div>
          <p className="hint">
            La recomendación se calcula automáticamente. Podés cambiar la fecha para planificar una
            compra futura.
          </p>
        </section>

        <article className="card purchase-result" aria-label="Resultado de la compra">
          {!recommendation ? (
            <div className="purchase-result-empty">
              <span className="eyebrow">Tarjeta recomendada</span>
              <p className="empty">Ingresá un monto para ver la mejor tarjeta.</p>
            </div>
          ) : (
            <>
              <div className="result-head">
                <div>
                  <span className="eyebrow">Tarjeta recomendada</span>
                  <h3>{recommendation.primary.name}</h3>
                </div>
                {recommendation.goldenDay && <span className="badge active">Día de oro</span>}
              </div>
              <div className="result-figures">
                <div>
                  <span className="muted small">Retorno</span>
                  <strong className="num">{recommendation.primary.returnRate}%</strong>
                </div>
                <div>
                  <span className="muted small">Ahorro estimado</span>
                  <strong className="num">{formatMoney(recommendation.primary.savings)}</strong>
                </div>
              </div>
              {recommendation.primary.note && (
                <p className="result-note">{recommendation.primary.note}</p>
              )}
              {recommendation.primary.countsTowardCap && (
                <p className="hint">
                  Se suma al tope mensual de {recommendation.primary.name}.
                </p>
              )}
              <div className="result-backup">
                <span className="eyebrow">Opción de respaldo</span>
                {recommendation.backup ? (
                  <div className="result-backup-body">
                    <strong>{recommendation.backup.name}</strong>
                    <span className="num">
                      {recommendation.backup.returnRate}% ·{' '}
                      {formatMoney(recommendation.backup.savings)}
                    </span>
                    {recommendation.backup.note && (
                      <p className="hint">{recommendation.backup.note}</p>
                    )}
                  </div>
                ) : (
                  <p className="muted small">Sin respaldo con retorno disponible.</p>
                )}
              </div>
              <div className="result-actions">
                <button
                  type="button"
                  onClick={() => void registerPurchase()}
                  disabled={saving || parsedAmount <= 0}
                >
                  {saving ? 'Registrando…' : 'Registrar esta compra'}
                </button>
              </div>
            </>
          )}
        </article>
      </div>

      <section className="card" aria-label="Topes mensuales">
        <div className="section-head">
          <div>
            <h3>Topes mensuales</h3>
            <p className="muted">
              Cashback acumulado de {formatMonth(month)}. Se reinicia automáticamente el día 1 de
              cada mes.
            </p>
          </div>
        </div>
        {loading && !data ? (
          <p className="muted">Cargando topes…</p>
        ) : (
          <div className="caps-grid">
            {caps.map((cap) => {
              const ratio = cap.limit > 0 ? Math.min(1, Math.max(0, cap.accumulated / cap.limit)) : 0
              const fillClass = cap.topped ? ' over' : ratio >= 0.8 ? ' near' : ''
              return (
                <div key={cap.cardId} className="cap-item">
                  <div className="cap-head">
                    <div className="cap-title">
                      <strong>{cap.name}</strong>
                      <span className="muted small">{CAP_DESCRIPTIONS[cap.cardId] ?? ''}</span>
                    </div>
                    <span className="num cap-amount">
                      {formatMoney(cap.accumulated)} / {formatMoney(cap.limit)}
                    </span>
                  </div>
                  <div className="progress" aria-hidden="true">
                    <span className={`progress-fill${fillClass}`} style={{ width: `${ratio * 100}%` }} />
                  </div>
                  <div className="cap-foot">
                    <span className="muted small">
                      {cap.topped ? 'Tope alcanzado' : `Disponible: ${formatMoney(cap.remaining)}`}
                    </span>
                  </div>
                </div>
              )
            })}
          </div>
        )}
      </section>

      <section className="card" aria-label="Compras registradas">
        <div className="section-head">
          <div>
            <h3>Compras registradas</h3>
            <p className="muted">Compras del mes usadas para calcular los topes.</p>
          </div>
        </div>
        {purchases.length === 0 ? (
          <p className="empty">No hay compras registradas este mes.</p>
        ) : (
          <ul className="tx-list" aria-label="Compras registradas del mes">
            {purchases.map((purchase) => (
              <li key={purchase.id} className="purchase-row">
                <div className="purchase-row-main">
                  <div className="purchase-row-title">
                    <strong>{purchase.cardName}</strong>
                    <span className="badge">{CATEGORY_LABELS[purchase.category] ?? purchase.category}</span>
                  </div>
                  <span className="muted small num">
                    {dateShort(purchase.date)} · Compra {formatMoney(purchase.amount)} · Retorno{' '}
                    {purchase.returnRate}% · Ahorro {formatMoney(purchase.savings)}
                    {purchase.countsTowardCap ? ' · suma al tope' : ''}
                  </span>
                </div>
                <button
                  type="button"
                  className="secondary small"
                  aria-label={`Eliminar compra de ${purchase.cardName}`}
                  onClick={() => setDeleting(purchase)}
                >
                  Eliminar
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <details className="card rules-panel">
        <summary className="rules-summary">
          <h3>Catálogo de tarjetas y reglas</h3>
          <span className="muted">7 tarjetas · días de oro</span>
        </summary>
        <div className="rules-body">
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Tarjeta</th>
                  <th>Reglas y beneficios</th>
                </tr>
              </thead>
              <tbody>
                {CARD_CATALOG.map((card) => (
                  <tr key={card.id}>
                    <td data-label="Tarjeta">
                      <strong>{card.name}</strong>
                      {card.cashbackLimit !== null && (
                        <span className="badge cap-badge">
                          Tope {formatMoney(card.cashbackLimit)}/mes
                        </span>
                      )}
                    </td>
                    <td data-label="Reglas" className="wrap-cell">
                      {card.rules}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="hint">
            Días de Oro: cada día 20, Emma Credicomer da 20% en supermercados y Niu da 10% en
            Gasolineras UNO. Cada día 25, Emma da 25% en Puma con tope de $10.00 (punto óptimo:
            $40.00; reportar en credicomer.com.sv).
          </p>
        </div>
      </details>

      {resetOpen && (
        <ConfirmDialog
          title="Reiniciar mes"
          message={`Se eliminarán las compras registradas de ${formatMonth(month)} y los topes volverán a cero.`}
          confirmLabel="Reiniciar"
          onCancel={() => setResetOpen(false)}
          onConfirm={confirmReset}
        />
      )}

      {deleting && (
        <ConfirmDialog
          title="Eliminar compra"
          message={`¿Eliminar la compra de ${deleting.cardName} por ${formatMoney(deleting.amount)}?`}
          confirmLabel="Eliminar"
          onCancel={() => setDeleting(null)}
          onConfirm={confirmDelete}
        />
      )}
    </section>
  )
}
