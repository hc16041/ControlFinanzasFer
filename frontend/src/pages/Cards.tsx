import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  api,
  errorMessage,
  type Account,
  type AdjustmentResult,
  type Category,
  type Transaction,
} from '../api/client'
import { AdjustBalanceModal } from '../components/AdjustBalanceModal'
import { Modal } from '../components/Modal'
import { MovementForm } from '../components/MovementForm'
import { useToast } from '../components/Toast'
import { dateShort, formatMoney } from '../lib/format'
import {
  TRANSACTION_TYPE_LABELS,
  transactionSignedAmount,
  transactionSubtitle,
  transactionTitle,
} from '../lib/transactions'

type CardModal = { kind: 'expense' | 'payment'; card: Account } | null

export function Cards() {
  const { showToast } = useToast()
  const [accounts, setAccounts] = useState<Account[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [selectedId, setSelectedId] = useState('')
  const [movements, setMovements] = useState<Transaction[] | null>(null)
  const [movementsLoading, setMovementsLoading] = useState(false)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [modal, setModal] = useState<CardModal>(null)
  const [adjusting, setAdjusting] = useState<Account | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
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
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [reloadKey])

  const cards = accounts.filter((account) => account.type === 'card' && !account.isArchived)
  const selectedCard = cards.find((card) => card.id === selectedId) ?? cards[0] ?? null

  useEffect(() => {
    if (!selectedCard) {
      setMovements(null)
      return
    }
    let active = true
    setMovementsLoading(true)
    api
      .getTransactions({ accountId: selectedCard.id })
      .then((result) => {
        if (active) setMovements(result.items)
      })
      .catch((err) => {
        if (active) {
          setMovements([])
          setError(errorMessage(err))
        }
      })
      .finally(() => {
        if (active) setMovementsLoading(false)
      })
    return () => {
      active = false
    }
  }, [selectedCard?.id, reloadKey])

  function handleSaved() {
    setModal(null)
    showToast('Movimiento guardado.')
    setReloadKey((value) => value + 1)
  }

  function handleAdjusted(result: AdjustmentResult) {
    setAdjusting(null)
    showToast('Ajuste registrado.')
    setReloadKey((value) => value + 1)
    void result
  }

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Tarjetas</h2>
          <p className="page-sub">Deuda, crédito disponible y próximos vencimientos.</p>
        </div>
        <Link to="/configuracion" className="secondary button-link">
          Administrar tarjetas
        </Link>
      </div>

      {error && (
        <div className="error-box" role="alert">
          <p>{error}</p>
          <button type="button" className="secondary small" onClick={() => setReloadKey((value) => value + 1)}>
            Reintentar
          </button>
        </div>
      )}

      {loading && accounts.length === 0 ? (
        <p className="muted">Cargando tarjetas…</p>
      ) : cards.length === 0 ? (
        <div className="card empty-card">
          <p className="empty">No tienes tarjetas activas.</p>
          <Link to="/configuracion" className="secondary button-link">
            Crear tarjeta en Configuración
          </Link>
        </div>
      ) : (
        <>
          <div className="card-grid">
            {cards.map((card) => {
              const active = selectedCard?.id === card.id
              return (
                <button
                  key={card.id}
                  type="button"
                  className={`card-tile${active ? ' active' : ''}`}
                  aria-pressed={active}
                  onClick={() => setSelectedId(card.id)}
                >
                  <div className="card-tile-head">
                    <strong>{card.name}</strong>
                    <span className="badge">Tarjeta</span>
                  </div>
                  <div className="card-tile-debt">
                    <span className="muted">Deuda</span>
                    <strong className="num">{formatMoney(card.debt ?? 0)}</strong>
                  </div>
                  {(card.balance ?? 0) > 0 && (
                    <div className="positive small">A favor: {formatMoney(card.balance)}</div>
                  )}
                  <div className="card-tile-meta">
                    <span>
                      Disponible:{' '}
                      {card.availableCredit === null ? 'Sin límite' : formatMoney(card.availableCredit)}
                    </span>
                    <span>
                      Corte: {card.nextCutoffDate ? dateShort(card.nextCutoffDate) : '—'} · Pago:{' '}
                      {card.nextDueDate ? dateShort(card.nextDueDate) : '—'}
                    </span>
                  </div>
                </button>
              )
            })}
          </div>

          {selectedCard && (
            <div className="card card-detail">
              <div className="section-head">
                <div>
                  <h3>{selectedCard.name}</h3>
                  <p className="muted">
                    {selectedCard.cutoffDay
                      ? `Corte día ${selectedCard.cutoffDay}`
                      : 'Sin día de corte configurado'}
                    {' · '}
                    {selectedCard.dueDay ? `Pago día ${selectedCard.dueDay}` : 'Sin día de pago configurado'}
                  </p>
                </div>
                <div className="actions wrap">
                  <button
                    type="button"
                    onClick={() => setModal({ kind: 'expense', card: selectedCard })}
                  >
                    Registrar gasto
                  </button>
                  <button
                    type="button"
                    className="secondary"
                    onClick={() => setModal({ kind: 'payment', card: selectedCard })}
                  >
                    Pagar tarjeta
                  </button>
                  <button
                    type="button"
                    className="secondary"
                    onClick={() => setAdjusting(selectedCard)}
                  >
                    Ajustar saldo
                  </button>
                </div>
              </div>

              <div className="metrics">
                <div className="metric">
                  <span>Deuda actual</span>
                  <strong className="num negative">{formatMoney(selectedCard.debt ?? 0)}</strong>
                </div>
                <div className="metric">
                  <span>Límite</span>
                  <strong className="num">
                    {selectedCard.creditLimit === null ? 'Sin límite' : formatMoney(selectedCard.creditLimit)}
                  </strong>
                </div>
                <div className="metric">
                  <span>Disponible</span>
                  <strong className={`num ${(selectedCard.availableCredit ?? 0) < 0 ? 'negative' : 'positive'}`}>
                    {selectedCard.availableCredit === null ? 'Sin límite' : formatMoney(selectedCard.availableCredit)}
                  </strong>
                </div>
                <div className="metric">
                  <span>Próximo corte</span>
                  <strong className="num">
                    {selectedCard.nextCutoffDate ? dateShort(selectedCard.nextCutoffDate) : '—'}
                  </strong>
                </div>
                <div className="metric">
                  <span>Próximo pago</span>
                  <strong className="num">
                    {selectedCard.nextDueDate ? dateShort(selectedCard.nextDueDate) : '—'}
                  </strong>
                </div>
              </div>

              <div className="list-head">
                <h3>Movimientos de la tarjeta</h3>
              </div>
              {movementsLoading && !movements ? (
                <p className="muted">Cargando movimientos…</p>
              ) : !movements || movements.length === 0 ? (
                <p className="empty">Sin movimientos para esta tarjeta.</p>
              ) : (
                <ul className="tx-list">
                  {movements.map((transaction) => {
                    const signed = transactionSignedAmount(transaction)
                    return (
                      <li key={transaction.id} className="tx-row compact">
                        <span className={`tx-dot tx-${transaction.type}`} aria-hidden="true" />
                        <div className="tx-main">
                          <div className="tx-title">
                            {transactionTitle(transaction)}{' '}
                            <span className="muted small">· {TRANSACTION_TYPE_LABELS[transaction.type]}</span>
                          </div>
                          <div className="tx-sub muted">
                            {dateShort(transaction.date)}
                            {transactionSubtitle(transaction) ? ` · ${transactionSubtitle(transaction)}` : ''}
                          </div>
                        </div>
                        <div
                          className={`tx-amount num ${
                            signed === null ? 'neutral' : signed < 0 ? 'negative' : 'positive'
                          }`}
                        >
                          {signed === null
                            ? formatMoney(transaction.amount)
                            : formatMoney(signed, { signed: true })}
                        </div>
                        <div />
                      </li>
                    )
                  })}
                </ul>
              )}
            </div>
          )}
        </>
      )}

      {modal && (
        <Modal
          title={modal.kind === 'expense' ? `Registrar gasto · ${modal.card.name}` : `Pagar tarjeta · ${modal.card.name}`}
          onClose={() => setModal(null)}
        >
          <MovementForm
            accounts={accounts}
            categories={categories}
            initialType={modal.kind === 'expense' ? 'expense' : 'transfer'}
            initialFromAccountId={modal.kind === 'expense' ? modal.card.id : undefined}
            initialToAccountId={modal.kind === 'payment' ? modal.card.id : undefined}
            lockType
            submitLabel={modal.kind === 'expense' ? 'Guardar gasto' : 'Registrar pago'}
            onSaved={handleSaved}
            onCancel={() => setModal(null)}
          />
        </Modal>
      )}

      {adjusting && (
        <AdjustBalanceModal account={adjusting} onClose={() => setAdjusting(null)} onSaved={handleAdjusted} />
      )}
    </section>
  )
}
