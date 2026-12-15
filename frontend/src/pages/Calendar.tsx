import { useEffect, useMemo, useState } from 'react'
import { api, errorMessage } from '../api/client'
import { formatMoney, MONTH_NAMES, MONTH_SHORT, WEEKDAY_SHORT } from '../lib/format'
import {
  buildEvents,
  debtMonthlyTotal,
  daysInMonth,
  EVENT_TYPE_LABELS,
  fixedMonthlyTotal,
  monthlyCommitment,
  sumEventAmounts,
  type CalendarCard,
  type CalendarEvent,
  type CalendarEventType,
} from '../lib/calendar'

const VISIBLE_TYPES: CalendarEventType[] = ['f', 'd', 'p', 'c']
const STORAGE_HIDE_KEY = 'cf-calendar-hide'
const TYPE_ORDER: Record<CalendarEventType, number> = { d: 0, p: 1, f: 2, c: 3 }

function normalizeText(value: string): string {
  return value
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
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

function readHidden(): Set<CalendarEventType> {
  try {
    const raw = localStorage.getItem(STORAGE_HIDE_KEY)
    if (!raw) return new Set()
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return new Set()
    return new Set(parsed.filter((item): item is CalendarEventType => VISIBLE_TYPES.includes(item as CalendarEventType)))
  } catch {
    return new Set()
  }
}

export function Calendar() {
  const today = useMemo(() => startOfDay(new Date()), [])
  const months = useMemo(() => monthsFrom(today, 13), [today])
  const [idx, setIdx] = useState(0)
  const [selDay, setSelDay] = useState(() => today.getDate())
  const [hidden, setHidden] = useState<Set<CalendarEventType>>(() => readHidden())
  const [query, setQuery] = useState('')
  const [range, setRange] = useState('30')
  const [cards, setCards] = useState<CalendarCard[]>([])
  const [cardsError, setCardsError] = useState<string | null>(null)

  useEffect(() => {
    let active = true
    api
      .getAccounts()
      .then((accounts) => {
        if (!active) return
        const cardItems = accounts
          .filter((account) => account.type === 'card' && !account.isArchived)
          .map((account) => ({
            id: account.id,
            name: account.name,
            cutoffDay: account.cutoffDay,
            dueDay: account.dueDay,
          }))
        setCards(cardItems)
      })
      .catch((err) => {
        if (active) setCardsError(errorMessage(err))
      })
    return () => {
      active = false
    }
  }, [])

  const { year, monthIndex } = months[idx]
  const events = useMemo(() => buildEvents(year, monthIndex, cards), [year, monthIndex, cards])
  const visibleEvents = events.filter((event) => !hidden.has(event.t))
  const selectedEvents = visibleEvents.filter((event) => event.d === selDay)
  const fixedTotal = sumEventAmounts(events.filter((event) => event.t === 'f'))
  const debtTotal = sumEventAmounts(events.filter((event) => event.t === 'd'))
  const monthTotal = fixedTotal + debtTotal

  const allUpcoming = useMemo(() => {
    const items: { event: CalendarEvent; year: number; monthIndex: number; date: Date }[] = []
    for (const month of months) {
      for (const event of buildEvents(month.year, month.monthIndex, cards)) {
        const date = new Date(month.year, month.monthIndex, event.d)
        if (date >= today) {
          items.push({ event, year: month.year, monthIndex: month.monthIndex, date })
        }
      }
    }
    return items.sort(
      (left, right) =>
        left.date.getTime() - right.date.getTime() ||
        TYPE_ORDER[left.event.t] - TYPE_ORDER[right.event.t],
    )
  }, [months, cards, today])

  const daysRange = Number(range)
  const rangeEnd = useMemo(() => {
    const end = new Date(today)
    end.setDate(end.getDate() + daysRange)
    return end
  }, [today, daysRange])

  const normalizedQuery = normalizeText(query.trim())
  const upcoming = allUpcoming.filter(({ event, date }) => {
    if (date > rangeEnd || hidden.has(event.t)) return false
    if (!normalizedQuery) return true
    const haystack = normalizeText(`${event.n} ${event.s} ${EVENT_TYPE_LABELS[event.t]}`)
    return haystack.includes(normalizedQuery)
  })
  const upcomingTotal = sumEventAmounts(upcoming.map((item) => item.event))

  const nextPayment = useMemo(() => {
    const payables = allUpcoming.filter(({ event }) => event.t !== 'c')
    const first = payables[0]
    if (!first) return null
    const sameDay = payables.filter((item) => item.date.getTime() === first.date.getTime())
    const amount = sumEventAmounts(sameDay.map((item) => item.event))
    return {
      dateLabel: `${first.date.getDate()} ${MONTH_SHORT[first.date.getMonth()]}`,
      label: `próximo pago: ${sameDay.map((item) => item.event.n).join(', ')}${amount ? ` · ${formatMoney(amount)}` : ''}`,
    }
  }, [allUpcoming])

  const nextSevenDaysTotal = useMemo(() => {
    const end = new Date(today)
    end.setDate(end.getDate() + 7)
    return sumEventAmounts(
      allUpcoming.filter(({ date }) => date <= end).map((item) => item.event),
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

  const offset = (new Date(year, monthIndex, 1).getDay() + 6) % 7
  const dayCount = daysInMonth(year, monthIndex)

  return (
    <section className="calendar-page">
      <div className="cal-hero">
        <h2>Calendario de pagos</h2>
        <p className="page-sub">Próximos 13 meses · gastos fijos, deudas y tarjetas</p>
        {cardsError && <p className="hint">No se pudieron cargar las tarjetas: {cardsError}</p>}
        <div className="kpis">
          <div className="kpi hot">
            <b>{nextPayment?.dateLabel ?? '—'}</b>
            <span>{nextPayment?.label ?? 'próximo pago'}</span>
          </div>
          <div className="kpi">
            <b>{formatMoney(nextSevenDaysTotal)}</b>
            <span>a pagar en los próximos 7 días</span>
          </div>
          <div className="kpi">
            <b>{formatMoney(monthlyCommitment())}</b>
            <span>
              compromiso mensual ({formatMoney(fixedMonthlyTotal())} fijos + {formatMoney(debtMonthlyTotal())} deudas)
            </span>
          </div>
        </div>
      </div>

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
            {VISIBLE_TYPES.map((type) => (
              <button
                key={type}
                type="button"
                className={hidden.has(type) ? 'off' : ''}
                onClick={() => toggleType(type)}
              >
                <i className={`dot ev-${type}`} />
                {EVENT_TYPE_LABELS[type]}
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
              const dayEvents = visibleEvents.filter((event) => event.d === day)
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
                  {dayEvents.map((event, eventIndex) => (
                    <span
                      key={`${event.t}-${event.n}-${eventIndex}`}
                      className={`pill ev-${event.t}`}
                      title={event.n}
                    >
                      {event.n}
                    </span>
                  ))}
                  <span className="dots">
                    {dayEvents.map((event, eventIndex) => (
                      <i key={`${event.t}-${eventIndex}`} className={`dot ev-${event.t}`} />
                    ))}
                  </span>
                </button>
              )
            })}
          </div>

          <div className="cal-totals">
            <div>
              <b>{formatMoney(fixedTotal)}</b>
              <span>gastos fijos</span>
            </div>
            <div>
              <b>{formatMoney(debtTotal)}</b>
              <span>cuotas de deudas</span>
            </div>
            <div>
              <b className="negative">{formatMoney(monthTotal)}</b>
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
                selectedEvents.map((event, index) => (
                  <EventItem
                    key={`${event.t}-${event.n}-${index}`}
                    event={event}
                    date={new Date(year, monthIndex, event.d)}
                    showWhen={false}
                  />
                ))
              )}
            </div>
          </div>

          <div className="cal-upcoming">
            <div className="cal-upcoming-head">
              <h3>Próximos</h3>
              <select aria-label="Periodo" value={range} onChange={(event) => setRange(event.target.value)}>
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
                upcoming.slice(0, 80).map(({ event, year: eventYear, monthIndex: eventMonth, date }, index) => (
                  <EventItem
                    key={`${eventYear}-${eventMonth}-${event.d}-${event.t}-${index}`}
                    event={event}
                    date={date}
                    showWhen
                  />
                ))
              )}
            </div>
            <div className="muted small">
              {upcoming.length} evento{upcoming.length === 1 ? '' : 's'}
              {upcomingTotal ? ` · ${formatMoney(upcomingTotal)}` : ''}
            </div>
          </div>
        </aside>
      </div>

      <p className="cal-note muted">
        Gasolina (100 US$) se reparte en 3 cargas los días 9, 20 y 25; el aporte a tu madre (200 US$: 100 el
        15 y 100 el 30) en dos partes el 15 y el 30; la comida (50 US$) entre los martes y jueves del mes. En
        febrero, lo del día 30 cae el último día del mes. Las tarjetas muestran fecha sin monto porque depende
        del estado de cuenta.
      </p>
    </section>
  )
}

function EventItem({
  event,
  date,
  showWhen,
}: {
  event: CalendarEvent
  date: Date
  showWhen: boolean
}) {
  const today = startOfDay(new Date())
  const days = Math.round((startOfDay(date).getTime() - today.getTime()) / 86400000)
  const when = days === 0 ? 'Hoy' : days === 1 ? 'Mañana' : `En ${days} días`
  return (
    <div className="cal-item">
      <div className="cal-item-date">
        <b>{date.getDate()}</b>
        <span>
          {WEEKDAY_SHORT[date.getDay()]}
          {showWhen ? ` ${MONTH_SHORT[date.getMonth()]}` : ''}
        </span>
      </div>
      <div className="cal-item-main">
        <div className="cal-item-name">
          <i className={`dot ev-${event.t}`} />
          {event.n}
        </div>
        <div className="cal-item-sub muted">{event.s}</div>
        {showWhen && <div className="cal-item-when">{when}</div>}
      </div>
      <div className="cal-item-amount">{event.a !== null ? formatMoney(event.a) : ''}</div>
    </div>
  )
}
