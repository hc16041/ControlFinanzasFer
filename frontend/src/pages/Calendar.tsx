import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react'
import {
  api,
  errorMessage,
  type Account,
  type CalendarData,
  type CalendarEvent,
  type CalendarEventType,
  type Category,
  type Debt,
  type RecurringRule,
  type RecurringRuleKind,
  type SavingsGoal,
} from '../api/client'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'
import {
  CALENDAR_TYPE_CLASS,
  CALENDAR_TYPE_LABELS,
  CALENDAR_TYPE_ORDER,
  CALENDAR_TYPES,
  calendarRange,
  ruleScheduleLabel,
  WEEKDAY_NAMES_BY_ISO,
} from '../lib/calendar'
import { dateLong, formatMoney, MONTH_NAMES, MONTH_SHORT, parseIsoDate, WEEKDAY_SHORT } from '../lib/format'
import { accountOptionLabel } from '../lib/transactions'

const STORAGE_HIDE_KEY = 'cf-calendar-hide'

interface EventWithDate {
  event: CalendarEvent
  date: Date
}

interface DayAmountRow {
  id: number
  day: string
  grossAmount: string
  discount: string
}

function startOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate())
}

function monthsFrom(start: Date, count: number): { year: number; monthIndex: number }[] {
  return Array.from({ length: count }, (_, index) => {
    const date = new Date(start.getFullYear(), start.getMonth() + index, 1)
    return { year: date.getFullYear(), monthIndex: date.getMonth() }
  })
}

function normalizeText(value: string): string {
  return value
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
}

function readHidden(): Set<CalendarEventType> {
  try {
    const raw = localStorage.getItem(STORAGE_HIDE_KEY)
    if (!raw) return new Set()
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return new Set()
    return new Set(parsed.filter((item): item is CalendarEventType => CALENDAR_TYPES.includes(item as CalendarEventType)))
  } catch {
    return new Set()
  }
}

function roundMoney(value: number): number {
  return Math.round(value * 100) / 100
}

function capitalize(value: string): string {
  return value.charAt(0).toUpperCase() + value.slice(1)
}

export function Calendar() {
  const { showToast } = useToast()
  const today = useMemo(() => startOfDay(new Date()), [])
  const months = useMemo(() => monthsFrom(today, 13), [today])
  const range = useMemo(() => calendarRange(today, 13), [today])
  const [idx, setIdx] = useState(0)
  const [selDay, setSelDay] = useState(() => today.getDate())
  const [hidden, setHidden] = useState<Set<CalendarEventType>>(() => readHidden())
  const [query, setQuery] = useState('')
  const [rangeDays, setRangeDays] = useState('30')
  const [data, setData] = useState<CalendarData | null>(null)
  const [rules, setRules] = useState<RecurringRule[]>([])
  const [accounts, setAccounts] = useState<Account[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [goals, setGoals] = useState<SavingsGoal[]>([])
  const [debts, setDebts] = useState<Debt[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [reloadKey, setReloadKey] = useState(0)
  const [payingEvent, setPayingEvent] = useState<CalendarEvent | null>(null)
  const [ruleModal, setRuleModal] = useState<{ mode: 'create' } | { mode: 'edit'; rule: RecurringRule } | null>(null)

  const reload = useCallback(() => setReloadKey((value) => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([
      api.getCalendar(range.from, range.to),
      api.getRecurringRules(true),
      api.getAccounts(true),
      api.getCategories(true),
      api.getSavingsGoals(),
      api.getDebts(),
    ])
      .then(([calendarData, ruleData, accountData, categoryData, goalData, debtData]) => {
        if (!active) return
        setData(calendarData)
        setRules(ruleData)
        setAccounts(accountData)
        setCategories(categoryData)
        setGoals(goalData)
        setDebts(debtData)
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
  }, [range.from, range.to, reloadKey])

  const eventsWithDate = useMemo<EventWithDate[]>(
    () => (data?.events ?? []).map((event) => ({ event, date: parseIsoDate(event.date) })),
    [data],
  )

  const { year, monthIndex } = months[idx]
  const monthEvents = eventsWithDate.filter(
    ({ date }) => date.getFullYear() === year && date.getMonth() === monthIndex,
  )
  const visibleMonthEvents = monthEvents.filter(({ event }) => !hidden.has(event.type))
  const selectedEvents = visibleMonthEvents.filter(({ date }) => date.getDate() === selDay)
  const fixedTotal = roundMoney(
    monthEvents
      .filter(({ event }) => event.type === 'expense')
      .reduce((total, { event }) => total + (event.amount ?? 0), 0),
  )
  const debtTotal = roundMoney(
    monthEvents
      .filter(({ event }) => event.type === 'debt')
      .reduce((total, { event }) => total + (event.amount ?? 0), 0),
  )
  const monthTotal = roundMoney(fixedTotal + debtTotal)

  const allUpcoming = useMemo(
    () =>
      eventsWithDate
        .filter(({ date }) => date >= today)
        .sort(
          (left, right) =>
            left.date.getTime() - right.date.getTime() ||
            CALENDAR_TYPE_ORDER[left.event.type] - CALENDAR_TYPE_ORDER[right.event.type] ||
            left.event.name.localeCompare(right.event.name, 'es'),
        ),
    [eventsWithDate, today],
  )

  const rangeEnd = useMemo(() => {
    const end = new Date(today)
    end.setDate(end.getDate() + Number(rangeDays))
    return end
  }, [today, rangeDays])

  const normalizedQuery = normalizeText(query.trim())
  const upcoming = allUpcoming.filter(({ event, date }) => {
    if (date > rangeEnd || hidden.has(event.type)) return false
    if (!normalizedQuery) return true
    const haystack = normalizeText(`${event.name} ${event.detail} ${CALENDAR_TYPE_LABELS[event.type]}`)
    return haystack.includes(normalizedQuery)
  })
  const upcomingTotal = roundMoney(
    upcoming.reduce((total, { event }) => total + (event.amount ?? 0), 0),
  )

  const nextPayment = useMemo(() => {
    const payables = allUpcoming.filter(({ event }) => event.type !== 'cardCutoff')
    const first = payables[0]
    if (!first) return null
    const sameDay = payables.filter(({ date }) => date.getTime() === first.date.getTime())
    const amount = roundMoney(sameDay.reduce((total, { event }) => total + (event.amount ?? 0), 0))
    return {
      dateLabel: `${first.date.getDate()} ${MONTH_SHORT[first.date.getMonth()]}`,
      label: `próximo pago: ${sameDay.map(({ event }) => event.name).join(', ')}${amount ? ` · ${formatMoney(amount)}` : ''}`,
    }
  }, [allUpcoming])

  const nextSevenDaysTotal = useMemo(() => {
    const end = new Date(today)
    end.setDate(end.getDate() + 7)
    return roundMoney(
      allUpcoming
        .filter(({ date }) => date <= end)
        .reduce((total, { event }) => total + (event.amount ?? 0), 0),
    )
  }, [allUpcoming, today])

  function toggleType(type: CalendarEventType) {
    setHidden((current) => {
      const next = new Set(current)
      if (next.has(type)) {
        next.delete(type)
      } else {
        next.add(type)
      }
      try {
        localStorage.setItem(STORAGE_HIDE_KEY, JSON.stringify([...next]))
      } catch {
        // Ignore storage errors.
      }
      return next
    })
  }

  function moveMonth(nextIndex: number) {
    if (nextIndex < 0 || nextIndex >= months.length) return
    setIdx(nextIndex)
    setSelDay(1)
  }

  async function toggleRuleArchived(rule: RecurringRule) {
    try {
      if (rule.isArchived) {
        await api.restoreRecurringRule(rule.id)
        showToast('Regla reactivada.')
      } else {
        await api.archiveRecurringRule(rule.id)
        showToast('Regla archivada.', 'info')
      }
      reload()
    } catch (err) {
      showToast(errorMessage(err), 'error')
    }
  }

  const offset = (new Date(year, monthIndex, 1).getDay() + 6) % 7
  const dayCount = new Date(year, monthIndex + 1, 0).getDate()
  const sortedRules = [...rules].sort(
    (left, right) => Number(left.isArchived) - Number(right.isArchived) || left.name.localeCompare(right.name, 'es'),
  )
  const activeAccounts = accounts.filter((account) => !account.isArchived)
  const activeGoals = goals.filter((goal) => !goal.isArchived)
  const savingsCategoryIds = new Set(
    categories.filter((category) => normalizeText(category.name) === 'ahorro').map((category) => category.id),
  )
  const gasolinaRule = sortedRules.find(
    (rule) => !rule.isArchived && normalizeText(rule.name) === 'gasolina',
  )
  const gasolinaNote = gasolinaRule?.dayAmounts.length
    ? `Gasolina: ${gasolinaRule.dayAmounts
        .map(
          (item) =>
            `día ${item.day} ${formatMoney(item.total)} (gasto ${formatMoney(item.grossAmount)} − descuento ${formatMoney(item.discount)})`,
        )
        .join(' · ')}.`
    : gasolinaRule
      ? `Gasolina (${formatMoney(gasolinaRule.amount)}) se reparte entre los días ${gasolinaRule.days.join(', ')}.`
      : ''

  return (
    <section className="calendar-page">
      <div className="cal-hero">
        <h2>Calendario de pagos</h2>
        <p className="page-sub">Próximos 13 meses · gastos fijos, deudas y tarjetas</p>
        <div className="kpis">
          <div className="kpi hot">
            <b className="num">{nextPayment?.dateLabel ?? '—'}</b>
            <span className="num">{nextPayment?.label ?? 'próximo pago'}</span>
          </div>
          <div className="kpi">
            <b className="num">{formatMoney(nextSevenDaysTotal)}</b>
            <span>a pagar en los próximos 7 días</span>
          </div>
          <div className="kpi">
            <b className="num">{formatMoney(data?.monthlyCommitment ?? 0)}</b>
            <span className="num">
              compromiso mensual ({formatMoney(data?.fixedTotal ?? 0)} fijos + {formatMoney(data?.debtTotal ?? 0)} deudas)
            </span>
          </div>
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
        <p className="muted">Cargando calendario…</p>
      ) : (
        <>
          <div className="cal-main">
            <div className="cal-left">
              <div className="cal-nav">
                <button
                  type="button"
                  className="icon-btn round"
                  aria-label="Mes anterior"
                  disabled={idx === 0}
                  onClick={() => moveMonth(idx - 1)}
                >
                  ‹
                </button>
                <h3>
                  {MONTH_NAMES[monthIndex]} {year}
                </h3>
                <button
                  type="button"
                  className="icon-btn round"
                  aria-label="Mes siguiente"
                  disabled={idx === months.length - 1}
                  onClick={() => moveMonth(idx + 1)}
                >
                  ›
                </button>
              </div>

              <div className="cal-months" role="tablist" aria-label="Meses">
                {months.map((month, index) => (
                  <button
                    key={`${month.year}-${month.monthIndex}`}
                    type="button"
                    className={index === idx ? 'on' : ''}
                    onClick={() => moveMonth(index)}
                  >
                    {MONTH_SHORT[month.monthIndex]} {String(month.year).slice(2)}
                  </button>
                ))}
              </div>

              <div className="cal-legend">
                {CALENDAR_TYPES.map((type) => (
                  <button
                    key={type}
                    type="button"
                    className={hidden.has(type) ? 'off' : ''}
                    onClick={() => toggleType(type)}
                  >
                    <i className={`dot ev-${CALENDAR_TYPE_CLASS[type]}`} />
                    {CALENDAR_TYPE_LABELS[type]}
                  </button>
                ))}
              </div>

              <div className="cal-grid">
                {['lun', 'mar', 'mié', 'jue', 'vie', 'sáb', 'dom'].map((weekday) => (
                  <div key={weekday} className="cal-wd">
                    {weekday}
                  </div>
                ))}
                {Array.from({ length: offset }, (_, index) => (
                  <div key={`empty-${index}`} className="cal-day empty" />
                ))}
                {Array.from({ length: dayCount }, (_, index) => {
                  const day = index + 1
                  const date = new Date(year, monthIndex, day)
                  const dayEvents = visibleMonthEvents.filter((item) => item.date.getDate() === day)
                  const classes = [
                    'cal-day',
                    date.getTime() === today.getTime() ? 'today' : '',
                    day === selDay ? 'sel' : '',
                    date < today ? 'past' : '',
                  ]
                    .filter(Boolean)
                    .join(' ')
                  return (
                    <button
                      key={day}
                      type="button"
                      className={classes}
                      aria-label={`${day} de ${MONTH_NAMES[monthIndex]}, ${dayEvents.length} eventos`}
                      onClick={() => setSelDay(day)}
                    >
                      <span className="cal-day-n">{day}</span>
                      {dayEvents.map(({ event }, eventIndex) => (
                        <span
                          key={`${event.type}-${event.name}-${eventIndex}`}
                          className={`pill ev-${CALENDAR_TYPE_CLASS[event.type]}`}
                          title={event.name}
                        >
                          {event.name}
                        </span>
                      ))}
                      <span className="dots">
                        {dayEvents.map(({ event }, eventIndex) => (
                          <i
                            key={`${event.type}-${eventIndex}`}
                            className={`dot ev-${CALENDAR_TYPE_CLASS[event.type]}`}
                          />
                        ))}
                      </span>
                    </button>
                  )
                })}
              </div>

              <div className="cal-totals">
                <div>
                  <b className="num">{formatMoney(fixedTotal)}</b>
                  <span>gastos fijos</span>
                </div>
                <div>
                  <b className="num">{formatMoney(debtTotal)}</b>
                  <span>cuotas de deudas</span>
                </div>
                <div>
                  <b className="negative num">{formatMoney(monthTotal)}</b>
                  <span>total del mes</span>
                </div>
              </div>
            </div>

            <aside className="cal-aside">
              <div className="cal-selected">
                <h3>
                  {selDay} de {MONTH_NAMES[monthIndex]} {year}
                </h3>
                <div className="cal-list">
                  {selectedEvents.length === 0 ? (
                    <p className="muted">Sin pagos este día.</p>
                  ) : (
                    selectedEvents.map(({ event, date }, index) => (
                      <EventItem
                        key={`${event.type}-${event.name}-${index}`}
                        event={event}
                        date={date}
                        showWhen={false}
                        onPay={setPayingEvent}
                      />
                    ))
                  )}
                </div>
              </div>

              <div className="cal-upcoming">
                <div className="cal-upcoming-head">
                  <h3>Próximos</h3>
                  <select aria-label="Periodo" value={rangeDays} onChange={(event) => setRangeDays(event.target.value)}>
                    <option value="30">30 días</option>
                    <option value="90">90 días</option>
                    <option value="400">Todo</option>
                  </select>
                </div>
                <input
                  type="search"
                  placeholder="Buscar: BAC, luz, corte…"
                  aria-label="Buscar pagos"
                  value={query}
                  onChange={(event) => setQuery(event.target.value)}
                />
                <div className="cal-list">
                  {upcoming.length === 0 ? (
                    <p className="muted">Sin resultados.</p>
                  ) : (
                    upcoming.slice(0, 80).map(({ event, date }, index) => (
                      <EventItem
                        key={`${event.date}-${event.type}-${event.name}-${index}`}
                        event={event}
                        date={date}
                        showWhen
                        onPay={setPayingEvent}
                      />
                    ))
                  )}
                </div>
                <div className="muted small num">
                  {upcoming.length} evento{upcoming.length === 1 ? '' : 's'}
                  {upcomingTotal ? ` · ${formatMoney(upcomingTotal)}` : ''}
                </div>
              </div>
            </aside>
          </div>

          <p className="cal-note muted num">
            {gasolinaNote ? `${gasolinaNote} ` : ''}El aporte a tu madre (200 US$: 100 el 15 y 100 el 30) en dos
            partes el 15 y el 30; la comida (50 US$) entre los martes y jueves del mes. En febrero, lo del día 30
            cae el último día del mes. Las tarjetas muestran fecha sin monto porque depende del estado de cuenta.
          </p>

          <details className="ledger-panel rules-panel">
            <summary className="rules-summary">
              <h3>Reglas recurrentes</h3>
              <span className="muted">
                {sortedRules.length} reglas · gastos fijos y cuotas
              </span>
            </summary>
            <div className="rules-body">
              <div className="list-head">
                <p className="muted small">
                  Gastos fijos y cuotas que generan el calendario. Las tarjetas salen de tus cuentas.
                </p>
                <button type="button" onClick={() => setRuleModal({ mode: 'create' })}>
                  Nueva regla
                </button>
              </div>
              {sortedRules.length === 0 ? (
                <p className="empty">No hay reglas recurrentes. Crea una para verla en el calendario.</p>
              ) : (
                <ul className="settings-list">
                  {sortedRules.map((rule) => (
                    <li key={rule.id} className={`settings-row${rule.isArchived ? ' archived' : ''}`}>
                      <div className="settings-main">
                        <div className="settings-title">
                          <strong>{rule.name}</strong>
                          <span className="badge">{rule.kind === 'debt' ? 'Cuota de deuda' : 'Gasto fijo'}</span>
                          {rule.isArchived && <span className="badge muted-badge">Archivada</span>}
                        </div>
                        <div className="settings-sub muted num">
                          {formatMoney(rule.amount)} · {ruleScheduleLabel(rule)} · {rule.categoryName}
                          {rule.accountName ? ` · ${rule.accountName}` : ''}
                          {rule.debtName ? ` · Deuda: ${rule.debtName}` : ''}
                        </div>
                      </div>
                      <div className="tx-actions">
                        <button
                          type="button"
                          className="secondary small"
                          onClick={() => setRuleModal({ mode: 'edit', rule })}
                        >
                          Editar
                        </button>
                        <button
                          type="button"
                          className="secondary small"
                          onClick={() => void toggleRuleArchived(rule)}
                        >
                          {rule.isArchived ? 'Reactivar' : 'Archivar'}
                        </button>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </details>
        </>
      )}

      {payingEvent && (
        <PayEventModal
          event={payingEvent}
          accounts={activeAccounts}
          goals={activeGoals}
          isSavings={Boolean(payingEvent.categoryId && savingsCategoryIds.has(payingEvent.categoryId))}
          linkedDebtName={
            payingEvent.recurringRuleId
              ? rules.find((rule) => rule.id === payingEvent.recurringRuleId)?.debtName ?? null
              : null
          }
          onClose={() => setPayingEvent(null)}
          onSaved={() => {
            setPayingEvent(null)
            showToast('Pago registrado.')
            reload()
          }}
        />
      )}

      {ruleModal && (
        <RuleModal
          rule={ruleModal.mode === 'edit' ? ruleModal.rule : null}
          categories={categories}
          accounts={accounts}
          debts={debts}
          onClose={() => setRuleModal(null)}
          onSaved={() => {
            setRuleModal(null)
            showToast('Regla guardada.')
            reload()
          }}
        />
      )}
    </section>
  )
}

function EventItem({
  event,
  date,
  showWhen,
  onPay,
}: {
  event: CalendarEvent
  date: Date
  showWhen: boolean
  onPay?: (event: CalendarEvent) => void
}) {
  const today = startOfDay(new Date())
  const days = Math.round((startOfDay(date).getTime() - today.getTime()) / 86400000)
  const when = days === 0 ? 'Hoy' : days === 1 ? 'Mañana' : `En ${days} días`
  const canPay = Boolean(event.recurringRuleId && !event.paid && onPay)
  return (
    <div className="cal-item">
      <div className="cal-item-date">
        <b className="num">{date.getDate()}</b>
        <span className="num">
          {WEEKDAY_SHORT[date.getDay()]}
          {showWhen ? ` ${MONTH_SHORT[date.getMonth()]}` : ''}
        </span>
      </div>
      <div className="cal-item-main">
        <div className="cal-item-name">
          <i className={`dot ev-${CALENDAR_TYPE_CLASS[event.type]}`} />
          {event.name}
          {event.paid && <span className="badge">Pagado</span>}
        </div>
        <div className="cal-item-sub muted">{event.detail}</div>
        {showWhen && <div className="cal-item-when num">{when}</div>}
        {canPay && (
          <button type="button" className="secondary small cal-pay-btn" onClick={() => onPay?.(event)}>
            Registrar pago
          </button>
        )}
      </div>
      <div className="cal-item-amount num">{event.amount !== null ? formatMoney(event.amount) : ''}</div>
    </div>
  )
}

export function PayEventModal({
  event,
  accounts,
  goals,
  isSavings,
  linkedDebtName = null,
  onClose,
  onSaved,
}: {
  event: CalendarEvent
  accounts: Account[]
  goals: SavingsGoal[]
  isSavings: boolean
  linkedDebtName?: string | null
  onClose: () => void
  onSaved: () => void
}) {
  const defaultAccountId =
    (event.defaultAccountId && accounts.find((account) => account.id === event.defaultAccountId)?.id) ||
    accounts.find((account) => account.type === 'bank' || account.type === 'cash')?.id ||
    accounts[0]?.id ||
    ''
  const [amount, setAmount] = useState(
    event.amount !== null ? String(Math.round(event.amount * 100) / 100) : '',
  )
  const [accountId, setAccountId] = useState(defaultAccountId)
  const [goalId, setGoalId] = useState(() => (goals.length === 1 ? goals[0].id : ''))
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(formEvent: FormEvent) {
    formEvent.preventDefault()
    setError(null)
    const numeric = Number(amount)
    if (!Number.isFinite(numeric) || numeric <= 0) {
      setError('Ingresa un monto mayor que cero.')
      return
    }
    if (!isSavings && !accountId) {
      setError('Elige una cuenta de origen.')
      return
    }
    if (isSavings && goals.length > 1 && !goalId) {
      setError('Elige la meta de ahorro.')
      return
    }
    if (!event.recurringRuleId) {
      setError('Este evento no se puede registrar como pago.')
      return
    }
    const selectedGoalId = isSavings
      ? goals.some((goal) => goal.id === goalId)
        ? goalId
        : goals.length === 1
          ? goals[0].id
          : undefined
      : undefined
    setBusy(true)
    try {
      await api.payCalendarOccurrence({
        recurringRuleId: event.recurringRuleId,
        occurrenceDate: event.date,
        amount: numeric,
        fromAccountId: isSavings ? undefined : accountId,
        note: note.trim() || undefined,
        goalId: selectedGoalId,
      })
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={`Registrar pago · ${event.name}`} onClose={onClose}>
      <p className="muted">
        {event.detail} · {dateLong(event.date)}
      </p>
      {linkedDebtName && (
        <p className="hint">
          Este pago también se registrará en la deuda «{linkedDebtName}» y recalculará su saldo.
        </p>
      )}
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>Monto (US$)</span>
            <input
              type="number"
              inputMode="decimal"
              min="0.01"
              step="0.01"
              value={amount}
              onChange={(changeEvent) => setAmount(changeEvent.target.value)}
              required
            />
          </label>
          {!isSavings && (
            <label className="field">
              <span>Cuenta de origen</span>
              <select value={accountId} onChange={(changeEvent) => setAccountId(changeEvent.target.value)}>
                <option value="">Elige una cuenta</option>
                {accounts.map((account) => (
                  <option key={account.id} value={account.id}>
                    {accountOptionLabel(account)}
                  </option>
                ))}
              </select>
            </label>
          )}
          {isSavings && goals.length > 1 && (
            <label className="field">
              <span>Meta de ahorro</span>
              <select value={goalId} onChange={(changeEvent) => setGoalId(changeEvent.target.value)}>
                <option value="">Elige una meta</option>
                {goals.map((goal) => (
                  <option key={goal.id} value={goal.id}>
                    {goal.name}
                  </option>
                ))}
              </select>
            </label>
          )}
          {isSavings && goals.length === 1 && (
            <p className="hint span-2">
              Se aplicará automáticamente a la meta «{goals[0].name}».
            </p>
          )}
          {isSavings && goals.length === 0 && (
            <p className="hint span-2">
              No hay metas activas; el pago solo actualizará el saldo de ahorro.
            </p>
          )}
          {isSavings && (
            <p className="hint span-2">
              Se agregará a la cuenta Ahorro. Si ya existe un ahorro registrado en esa fecha, se vincula sin
              duplicarlo.
            </p>
          )}
          <label className="field span-2">
            <span>Nota (opcional)</span>
            <input
              type="text"
              maxLength={500}
              placeholder={event.name}
              value={note}
              onChange={(changeEvent) => setNote(changeEvent.target.value)}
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
            {busy ? 'Registrando…' : 'Registrar pago'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function RuleModal({
  rule,
  categories,
  accounts,
  debts,
  onClose,
  onSaved,
}: {
  rule: RecurringRule | null
  categories: Category[]
  accounts: Account[]
  debts: Debt[]
  onClose: () => void
  onSaved: () => void
}) {
  const initialDayAmounts = rule?.dayAmounts ?? []
  const [name, setName] = useState(rule?.name ?? '')
  const [kind, setKind] = useState<RecurringRuleKind>(rule?.kind ?? 'expense')
  const [amount, setAmount] = useState(rule ? String(rule.amount) : '')
  const [categoryId, setCategoryId] = useState(rule?.categoryId ?? '')
  const [accountId, setAccountId] = useState(rule?.accountId ?? '')
  const [debtId, setDebtId] = useState(rule?.debtId ?? '')
  const [scheduleMode, setScheduleMode] = useState<'days' | 'weekdays'>(
    rule && rule.weekdays.length > 0 ? 'weekdays' : 'days',
  )
  const [daysText, setDaysText] = useState(rule ? rule.days.join(', ') : '')
  const [weekdays, setWeekdays] = useState<number[]>(rule?.weekdays ?? [])
  const [customDays, setCustomDays] = useState(initialDayAmounts.length > 0)
  const [dayAmountRows, setDayAmountRows] = useState<DayAmountRow[]>(() =>
    initialDayAmounts.map((item, index) => ({
      id: index,
      day: String(item.day),
      grossAmount: String(item.grossAmount),
      discount: String(item.discount),
    })),
  )
  const [rowSequence, setRowSequence] = useState(initialDayAmounts.length)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const categoryOptions = categories.filter(
    (category) => category.kind === 'expense' && (!category.isArchived || category.id === rule?.categoryId),
  )
  const accountOptions = accounts.filter(
    (account) => !account.isArchived || account.id === rule?.accountId,
  )
  const debtOptions = debts.filter(
    (debt) => debt.kind !== 'card' && (!debt.isArchived || debt.id === rule?.debtId),
  )
  const usesCustomDays = scheduleMode === 'days' && customDays

  function toggleWeekday(day: number) {
    setWeekdays((current) =>
      current.includes(day) ? current.filter((item) => item !== day) : [...current, day],
    )
  }

  function toggleCustomDays(enabled: boolean) {
    setCustomDays(enabled)
    if (!enabled || dayAmountRows.length > 0) return
    const tokens = daysText
      .split(/[\s,]+/)
      .map((token) => token.trim())
      .filter(Boolean)
    const parsed = tokens.map(Number).filter((value) => Number.isInteger(value) && value >= 1 && value <= 31)
    const uniqueDays = Array.from(new Set(parsed)).sort((left, right) => left - right)
    const nextRows =
      uniqueDays.length > 0
        ? uniqueDays.map((day, index) => ({
            id: rowSequence + index + 1,
            day: String(day),
            grossAmount: '',
            discount: '',
          }))
        : [{ id: rowSequence + 1, day: '', grossAmount: '', discount: '' }]
    setRowSequence(rowSequence + nextRows.length)
    setDayAmountRows(nextRows)
  }

  function updateRow(id: number, field: 'day' | 'grossAmount' | 'discount', value: string) {
    setDayAmountRows((rows) => rows.map((row) => (row.id === id ? { ...row, [field]: value } : row)))
  }

  function removeRow(id: number) {
    setDayAmountRows((rows) => rows.filter((row) => row.id !== id))
  }

  function addRow() {
    const id = rowSequence + 1
    setRowSequence(id)
    setDayAmountRows((rows) => [...rows, { id, day: '', grossAmount: '', discount: '' }])
  }

  function rowTotal(row: DayAmountRow): number {
    const gross = Number(row.grossAmount)
    const discount = row.discount.trim() === '' ? 0 : Number(row.discount)
    if (!Number.isFinite(gross) || !Number.isFinite(discount)) return 0
    return Math.round((gross - discount) * 100) / 100
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    const trimmedName = name.trim()
    if (!trimmedName) {
      setError('El nombre es obligatorio.')
      return
    }
    if (!categoryId) {
      setError('Elige una categoría.')
      return
    }

    const numericAmountInput = Number(amount)
    if (!usesCustomDays && (!Number.isFinite(numericAmountInput) || numericAmountInput <= 0)) {
      setError('Ingresa un monto mayor que cero.')
      return
    }

    let days: number[] = []
    let selectedWeekdays: number[] = []
    let dayAmounts: { day: number; grossAmount: number; discount: number }[] = []
    let finalAmount = numericAmountInput
    if (scheduleMode === 'days') {
      if (usesCustomDays) {
        if (dayAmountRows.length === 0) {
          setError('Agrega al menos un día con su gasto.')
          return
        }
        const seenDays = new Set<number>()
        const parsedRows: { day: number; grossAmount: number; discount: number }[] = []
        for (let index = 0; index < dayAmountRows.length; index += 1) {
          const row = dayAmountRows[index]
          const day = Number(row.day)
          if (row.day.trim() === '' || !Number.isInteger(day) || day < 1 || day > 31) {
            setError(`El día de la fila ${index + 1} debe ser un entero entre 1 y 31.`)
            return
          }
          if (seenDays.has(day)) {
            setError(`El día ${day} está repetido en los montos por día.`)
            return
          }
          seenDays.add(day)
          const gross = Number(row.grossAmount)
          if (row.grossAmount.trim() === '' || !Number.isFinite(gross) || gross <= 0) {
            setError(`Ingresa un gasto mayor que cero para el día ${day}.`)
            return
          }
          const discount = row.discount.trim() === '' ? 0 : Number(row.discount)
          if (!Number.isFinite(discount) || discount < 0) {
            setError(`El descuento del día ${day} no es válido.`)
            return
          }
          if (discount >= gross) {
            setError(`El descuento del día ${day} debe ser menor que el gasto.`)
            return
          }
          parsedRows.push({ day, grossAmount: gross, discount })
        }
        parsedRows.sort((left, right) => left.day - right.day)
        dayAmounts = parsedRows
        days = parsedRows.map((item) => item.day)
        finalAmount =
          Math.round(parsedRows.reduce((total, item) => total + item.grossAmount - item.discount, 0) * 100) /
          100
      } else {
        const tokens = daysText
          .split(/[\s,]+/)
          .map((token) => token.trim())
          .filter(Boolean)
        if (tokens.length === 0) {
          setError('Escribe al menos un día del mes.')
          return
        }
        const parsed = tokens.map(Number)
        if (parsed.some((value) => !Number.isInteger(value) || value < 1 || value > 31)) {
          setError('Los días deben ser números enteros entre 1 y 31.')
          return
        }
        days = Array.from(new Set(parsed)).sort((left, right) => left - right)
      }
    } else {
      if (weekdays.length === 0) {
        setError('Elige al menos un día de la semana.')
        return
      }
      selectedWeekdays = [...weekdays].sort((left, right) => left - right)
    }

    setBusy(true)
    try {
      const payload = {
        name: trimmedName,
        kind,
        amount: finalAmount,
        categoryId,
        accountId: accountId || null,
        days,
        weekdays: selectedWeekdays,
        dayAmounts,
        debtId: kind === 'debt' && debtId ? debtId : null,
      }
      if (rule) {
        await api.updateRecurringRule(rule.id, payload)
      } else {
        await api.createRecurringRule(payload)
      }
      onSaved()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={rule ? 'Editar regla' : 'Nueva regla'} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        <div className="form-grid">
          <label className="field">
            <span>Nombre</span>
            <input
              type="text"
              maxLength={80}
              placeholder="Ej. Internet"
              value={name}
              onChange={(event) => setName(event.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Tipo</span>
            <select
              value={kind}
              onChange={(event) => {
                const nextKind = event.target.value as RecurringRuleKind
                setKind(nextKind)
                if (nextKind !== 'debt') setDebtId('')
              }}
            >
              <option value="expense">Gasto fijo</option>
              <option value="debt">Cuota de deuda</option>
            </select>
          </label>
          {!usesCustomDays && (
            <label className="field">
              <span>Monto mensual (US$)</span>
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
          )}
          <label className="field">
            <span>Categoría</span>
            <select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
              <option value="">Elige una categoría</option>
              {categoryOptions.map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                  {category.isArchived ? ' (archivada)' : ''}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            <span>Cuenta por defecto (opcional)</span>
            <select value={accountId} onChange={(event) => setAccountId(event.target.value)}>
              <option value="">Sin cuenta por defecto</option>
              {accountOptions.map((account) => (
                <option key={account.id} value={account.id}>
                  {accountOptionLabel(account)}
                </option>
              ))}
            </select>
          </label>
          {kind === 'debt' && (
            <>
              <label className="field span-2">
                <span>Deuda vinculada (opcional)</span>
                <select value={debtId} onChange={(event) => setDebtId(event.target.value)}>
                  <option value="">Sin vínculo</option>
                  {debtOptions.map((debt) => (
                    <option key={debt.id} value={debt.id}>
                      {debt.name}
                    </option>
                  ))}
                </select>
              </label>
              <p className="hint span-2">
                Si vinculás una deuda, al registrar el pago en el calendario también se registrará el pago en
                Deudas y se recalculará su saldo.
              </p>
            </>
          )}
          <div className="field span-2">
            <span>Horario</span>
            <div className="segmented" role="radiogroup" aria-label="Horario de la regla">
              <button
                type="button"
                role="radio"
                aria-checked={scheduleMode === 'days'}
                className={scheduleMode === 'days' ? 'active' : ''}
                onClick={() => setScheduleMode('days')}
              >
                Días del mes
              </button>
              <button
                type="button"
                role="radio"
                aria-checked={scheduleMode === 'weekdays'}
                className={scheduleMode === 'weekdays' ? 'active' : ''}
                onClick={() => setScheduleMode('weekdays')}
              >
                Días de la semana
              </button>
            </div>
          </div>

          {scheduleMode === 'days' ? (
            <>
              <label className="inline-check span-2">
                <input
                  type="checkbox"
                  checked={customDays}
                  onChange={(event) => toggleCustomDays(event.target.checked)}
                />
                <span>Montos distintos por día (con descuento)</span>
              </label>
              {customDays ? (
                <div className="day-amounts span-2">
                  {dayAmountRows.map((row, index) => (
                    <div key={row.id} className="day-amount-row">
                      <label className="field">
                        <span>Día</span>
                        <input
                          type="number"
                          min="1"
                          max="31"
                          step="1"
                          inputMode="numeric"
                          aria-label={`Día de fila ${index + 1}`}
                          value={row.day}
                          onChange={(event) => updateRow(row.id, 'day', event.target.value)}
                        />
                      </label>
                      <label className="field">
                        <span>Gasto (US$)</span>
                        <input
                          type="number"
                          min="0.01"
                          step="0.01"
                          inputMode="decimal"
                          placeholder="0.00"
                          aria-label={`Gasto de fila ${index + 1} (US$)`}
                          value={row.grossAmount}
                          onChange={(event) => updateRow(row.id, 'grossAmount', event.target.value)}
                        />
                      </label>
                      <label className="field">
                        <span>Descuento (US$)</span>
                        <input
                          type="number"
                          min="0"
                          step="0.01"
                          inputMode="decimal"
                          placeholder="0.00"
                          aria-label={`Descuento de fila ${index + 1} (US$)`}
                          value={row.discount}
                          onChange={(event) => updateRow(row.id, 'discount', event.target.value)}
                        />
                      </label>
                      <div className="day-amount-total">
                        <span>Total</span>
                        <strong className="num">{formatMoney(rowTotal(row))}</strong>
                      </div>
                      <button
                        type="button"
                        className="icon-btn"
                        aria-label={`Quitar día de fila ${index + 1}`}
                        onClick={() => removeRow(row.id)}
                      >
                        ×
                      </button>
                    </div>
                  ))}
                  <div>
                    <button type="button" className="secondary small" onClick={addRow}>
                      Agregar día
                    </button>
                  </div>
                  <p className="hint">
                    El total de cada día es gasto − descuento; el monto mensual de la regla es la suma de los
                    totales.
                  </p>
                </div>
              ) : (
                <>
                  <label className="field span-2">
                    <span>Días del mes (1–31)</span>
                    <input
                      type="text"
                      placeholder="Ej. 9, 20, 25"
                      value={daysText}
                      onChange={(event) => setDaysText(event.target.value)}
                    />
                  </label>
                  <p className="hint span-2">
                    Separa los días con coma. El monto se reparte entre las fechas; el día 30 o 31 se ajusta al
                    último día del mes.
                  </p>
                </>
              )}
            </>
          ) : (
            <div className="span-2">
              <div className="weekday-grid" role="group" aria-label="Días de la semana">
                {[1, 2, 3, 4, 5, 6, 7].map((day) => (
                  <label key={day} className="weekday-option">
                    <input
                      type="checkbox"
                      checked={weekdays.includes(day)}
                      onChange={() => toggleWeekday(day)}
                    />
                    <span>{capitalize(WEEKDAY_NAMES_BY_ISO[day])}</span>
                  </label>
                ))}
              </div>
              <p className="hint">
                Se repite cada semana en los días elegidos; el monto se reparte entre las ocurrencias del mes.
              </p>
            </div>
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
            {busy ? 'Guardando…' : 'Guardar regla'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
