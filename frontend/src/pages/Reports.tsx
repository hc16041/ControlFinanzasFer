import { useCallback, useEffect, useState } from 'react'
import {
  api,
  errorMessage,
  type CardsReport,
  type EvolutionReport,
  type SummaryReport,
} from '../api/client'
import { MonthNav } from '../components/MonthNav'
import { formatMoney, formatMonth, formatMonthShort, monthKey } from '../lib/format'

export function Reports() {
  const [month, setMonth] = useState(() => monthKey())
  const [summary, setSummary] = useState<SummaryReport | null>(null)
  const [evolution, setEvolution] = useState<EvolutionReport | null>(null)
  const [cards, setCards] = useState<CardsReport | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([
      api.getReportSummary(month),
      api.getReportEvolution(month, 12),
      api.getReportCards(month),
    ])
      .then(([summaryData, evolutionData, cardsData]) => {
        if (!active) return
        setSummary(summaryData)
        setEvolution(evolutionData)
        setCards(cardsData)
      })
      .catch((err) => {
        if (active) {
          setError(errorMessage(err))
          setSummary(null)
          setEvolution(null)
          setCards(null)
        }
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [month, reloadKey])

  function exportCsv() {
    if (!summary || summary.categories.length === 0) return
    const header = ['Categoría', 'Este mes', 'Mes anterior', 'Variación']
    const rows = summary.categories.map((category) => [
      category.categoryName,
      category.amount.toFixed(2),
      category.previousAmount.toFixed(2),
      category.variation.toFixed(2),
    ])
    const csv = [header, ...rows]
      .map((columns) => columns.map((value) => `"${value.replace(/"/g, '""')}"`).join(';'))
      .join('\r\n')
    const blob = new Blob([`\ufeff${csv}`], { type: 'text/csv;charset=utf-8;' })
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = `reporte-categorias-${month}.csv`
    document.body.appendChild(link)
    link.click()
    link.remove()
    URL.revokeObjectURL(url)
  }

  const maxEvolution = Math.max(
    1,
    ...(evolution?.items.flatMap((item) => [item.expenses, item.income]) ?? [1]),
  )

  return (
    <section>
      <div className="page-head">
        <div>
          <h2>Reportes</h2>
          <p className="page-sub">Gastos por categoría, evolución mensual y resumen de tarjetas.</p>
        </div>
        <MonthNav month={month} onChange={setMonth} />
      </div>

      {error && (
        <div className="error-box" role="alert">
          <p>{error}</p>
          <button type="button" className="secondary small" onClick={reload}>
            Reintentar
          </button>
        </div>
      )}

      {loading && !summary && !error ? (
        <p className="muted">Cargando reportes…</p>
      ) : summary ? (
        <>
          <div className="metrics metrics-four">
            <div className="metric">
              <span>Gastos del mes</span>
              <strong className="num negative">{formatMoney(summary.totalExpenses)}</strong>
            </div>
            <div className="metric">
              <span>Ingresos del mes</span>
              <strong className="num positive">{formatMoney(summary.totalIncome)}</strong>
            </div>
            <div className="metric">
              <span>Neto</span>
              <strong className={`num ${summary.net < 0 ? 'negative' : 'positive'}`}>
                {formatMoney(summary.net, { signed: true })}
              </strong>
            </div>
            <div className="metric">
              <span>Gastos mes anterior</span>
              <strong className="num">{formatMoney(summary.totalPreviousExpenses)}</strong>
            </div>
          </div>

          <div className="card">
            <div className="section-head">
              <div>
                <h3>Gasto por categoría · {formatMonth(month)}</h3>
                <p className="muted">Comparado con el mes anterior.</p>
              </div>
              <button
                type="button"
                className="secondary small"
                onClick={exportCsv}
                disabled={summary.categories.length === 0}
              >
                Exportar CSV
              </button>
            </div>
            {summary.categories.length === 0 ? (
              <p className="empty">Sin gastos registrados en este mes ni en el anterior.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Categoría</th>
                      <th className="num-col">Este mes</th>
                      <th className="num-col">Mes anterior</th>
                      <th className="num-col">Variación</th>
                    </tr>
                  </thead>
                  <tbody>
                    {summary.categories.map((category) => (
                      <tr key={category.categoryId}>
                        <td data-label="Categoría">{category.categoryName}</td>
                        <td className="num-col num" data-label="Este mes">{formatMoney(category.amount)}</td>
                        <td className="num-col num muted" data-label="Mes anterior">{formatMoney(category.previousAmount)}</td>
                        <td
                          data-label="Variación"
                          className={`num-col num ${
                            category.variation > 0
                              ? 'negative'
                              : category.variation < 0
                                ? 'positive'
                                : 'muted'
                          }`}
                        >
                          {formatMoney(category.variation, { signed: true })}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                  <tfoot>
                    <tr>
                      <td>Total</td>
                      <td className="num-col num">{formatMoney(summary.totalExpenses)}</td>
                      <td className="num-col num">{formatMoney(summary.totalPreviousExpenses)}</td>
                      <td className="num-col num">
                        {formatMoney(summary.totalExpenses - summary.totalPreviousExpenses, { signed: true })}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <div className="section-head">
              <div>
                <h3>Evolución mensual</h3>
                <p className="muted">Últimos 12 meses hasta {formatMonth(month)}.</p>
              </div>
              <div className="chart-legend">
                <span>
                  <i className="legend-dot expense" /> Gastos
                </span>
                <span>
                  <i className="legend-dot income" /> Ingresos
                </span>
              </div>
            </div>
            {evolution && evolution.items.length > 0 ? (
              <div className="evo-list">
                {evolution.items.map((item) => (
                  <div
                    key={item.month}
                    className="evo-row"
                    aria-label={`${formatMonth(item.month)}: gastos ${formatMoney(item.expenses)}, ingresos ${formatMoney(item.income)}, neto ${formatMoney(item.net)}`}
                  >
                    <span className="evo-month">{formatMonthShort(item.month)}</span>
                    <div className="evo-bars">
                      <span
                        className="evo-bar expense"
                        style={{ width: `${Math.max(0, (item.expenses / maxEvolution) * 100)}%` }}
                      />
                      <span
                        className="evo-bar income"
                        style={{ width: `${Math.max(0, (item.income / maxEvolution) * 100)}%` }}
                      />
                    </div>
                    <span className={`evo-net num ${item.net < 0 ? 'negative' : 'positive'}`}>
                      {formatMoney(item.net, { signed: true })}
                    </span>
                  </div>
                ))}
              </div>
            ) : (
              <p className="empty">Sin datos para la evolución.</p>
            )}
          </div>

          <div className="card">
            <div className="section-head">
              <div>
                <h3>Tarjetas · {formatMonth(month)}</h3>
                <p className="muted">Deuda actual, consumos y pagos del mes.</p>
              </div>
            </div>
            {!cards || cards.items.length === 0 ? (
              <p className="empty">No hay tarjetas activas.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Tarjeta</th>
                      <th className="num-col">Deuda actual</th>
                      <th className="num-col">Límite</th>
                      <th className="num-col">Disponible</th>
                      <th className="num-col">Gastos del mes</th>
                      <th className="num-col">Pagos del mes</th>
                    </tr>
                  </thead>
                  <tbody>
                    {cards.items.map((card) => (
                      <tr key={card.accountId}>
                        <td data-label="Tarjeta">{card.name}</td>
                        <td className="num-col num negative" data-label="Deuda actual">{formatMoney(card.debt)}</td>
                        <td className="num-col num" data-label="Límite">
                          {card.creditLimit === null ? 'Sin límite' : formatMoney(card.creditLimit)}
                        </td>
                        <td
                          data-label="Disponible"
                          className={`num-col num ${
                            card.availableCredit !== null && card.availableCredit < 0 ? 'negative' : ''
                          }`}
                        >
                          {card.availableCredit === null ? '—' : formatMoney(card.availableCredit)}
                        </td>
                        <td className="num-col num" data-label="Gastos del mes">{formatMoney(card.charges)}</td>
                        <td className="num-col num positive" data-label="Pagos del mes">{formatMoney(card.payments)}</td>
                      </tr>
                    ))}
                  </tbody>
                  <tfoot>
                    <tr>
                      <td>Total</td>
                      <td className="num-col num">{formatMoney(cards.totalDebt)}</td>
                      <td className="num-col num">{formatMoney(cards.totalCreditLimit)}</td>
                      <td
                        className={`num-col num ${
                          cards.totalAvailableCredit < 0 ? 'negative' : ''
                        }`}
                      >
                        {formatMoney(cards.totalAvailableCredit)}
                      </td>
                      <td className="num-col num">{formatMoney(cards.totalCharges)}</td>
                      <td className="num-col num">{formatMoney(cards.totalPayments)}</td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            )}
          </div>
        </>
      ) : null}
    </section>
  )
}
