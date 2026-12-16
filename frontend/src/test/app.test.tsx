import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../App'

const accounts = [
  {
    id: 'bank-1',
    name: 'Banco',
    type: 'bank',
    balance: 900,
    creditLimit: null,
    cutoffDay: null,
    dueDay: null,
    isArchived: false,
    debt: null,
    availableCredit: null,
    nextCutoffDate: null,
    nextDueDate: null,
  },
  {
    id: 'card-1',
    name: 'BAC',
    type: 'card',
    balance: -50,
    creditLimit: 500,
    cutoffDay: 3,
    dueDay: 25,
    isArchived: false,
    debt: 50,
    availableCredit: 450,
    nextCutoffDate: '2027-01-03',
    nextDueDate: '2026-12-25',
  },
  {
    id: 'savings-1',
    name: 'Ahorro',
    type: 'savings',
    balance: 100,
    creditLimit: null,
    cutoffDay: null,
    dueDay: null,
    isArchived: false,
    debt: null,
    availableCredit: null,
    nextCutoffDate: null,
    nextDueDate: null,
  },
]

const categories = [
  { id: 'cat-food', name: 'Alimentación', kind: 'expense', isArchived: false },
  { id: 'cat-salary', name: 'Salario', kind: 'income', isArchived: false },
]

const expense = {
  id: 'tx-1',
  type: 'expense',
  amount: 50,
  date: '2026-12-15',
  fromAccountId: 'card-1',
  fromAccountName: 'BAC',
  toAccountId: null,
  toAccountName: null,
  categoryId: 'cat-food',
  categoryName: 'Alimentación',
  note: null,
  createdAt: '2026-12-15T12:00:00Z',
}

const savingsMovement = {
  ...expense,
  id: 'tx-2',
  type: 'savings',
  amount: 100,
  fromAccountId: null,
  fromAccountName: null,
  toAccountId: 'savings-1',
  toAccountName: 'Ahorro',
  categoryId: null,
  categoryName: null,
  note: 'ahorro del mes',
}

const calendarEvents = [
  {
    date: '2026-12-09',
    type: 'expense',
    name: 'Gasolina',
    amount: 33.333333333333336,
    detail: 'Transporte · parte de 100,00 US$',
    recurringRuleId: 'rule-1',
    categoryId: 'cat-food',
    defaultAccountId: null,
    cardAccountId: null,
    paid: false,
    paidTransactionId: null,
  },
  {
    date: '2026-12-25',
    type: 'cardPayment',
    name: 'Pago BAC',
    amount: null,
    detail: 'Fecha límite de pago',
    recurringRuleId: null,
    categoryId: null,
    defaultAccountId: null,
    cardAccountId: 'card-1',
    paid: false,
    paidTransactionId: null,
  },
]

const recurringRules = [
  {
    id: 'rule-1',
    name: 'Gasolina',
    kind: 'expense',
    amount: 100,
    categoryId: 'cat-food',
    categoryName: 'Alimentación',
    accountId: null,
    accountName: null,
    days: [9, 20, 25],
    weekdays: [],
    isArchived: false,
    dayAmounts: [
      { day: 9, grossAmount: 35, discount: 2.1, total: 32.9 },
      { day: 20, grossAmount: 40, discount: 4, total: 36 },
      { day: 25, grossAmount: 40, discount: 10, total: 30 },
    ],
  },
]

const debtFixtures = [
  {
    id: 'debt-1',
    name: 'Niu',
    kind: 'card',
    annualRate: null,
    balance: 1000,
    balanceDate: '2026-12-15',
    monthlyPayment: 0,
    dueDay: 16,
    accountId: 'card-1',
    accountName: 'Niu',
    isArchived: false,
    capitalBalance: 1000,
    accruedInterest: 0,
    totalBalance: 1000,
    payments: [],
  },
]

const debtAnalysisFixture = {
  asOfDate: '2026-12-15',
  extraMonthly: 0,
  totalBalance: 1000,
  totalMonthlyPayment: 0,
  snowball: [
    {
      rank: 1,
      id: 'debt-1',
      name: 'Niu',
      kind: 'card',
      annualRate: null,
      capitalBalance: 1000,
      accruedInterest: 0,
      totalBalance: 1000,
      monthlyPayment: 0,
      dueDay: 16,
      payoffMonth: null,
      payoffDate: null,
    },
  ],
  projection: { months: 600, payoffDate: null, totalInterest: 0, totalPaid: 0, nonAmortizing: true },
  baseline: { months: 600, payoffDate: null, totalInterest: 0, totalPaid: 0, nonAmortizing: true },
}

const savingsGoals = [
  {
    id: 'goal-1',
    name: 'Viaje',
    targetAmount: 500,
    targetDate: null,
    savedAmount: 100,
    remaining: 400,
    progress: 0.2,
    isArchived: false,
    movements: [
      {
        id: 'goal-mov-1',
        type: 'contribution',
        amount: 100,
        date: '2026-12-05',
        note: 'inicial',
      },
    ],
  },
]

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('App navigation smoke', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input)
        if (url === '/api/auth/me') return ok({ email: 'owner@example.test' })
        if (url.startsWith('/api/accounts')) return ok(accounts)
        if (url.startsWith('/api/categories')) return ok(categories)
        if (url.startsWith('/api/transactions')) {
          const items = url.includes('accountId=savings-1') ? [] : [expense]
          return ok({ items, totalExpenses: 50, totalIncome: 0 })
        }
        if (url.startsWith('/api/budgets')) {
          return ok({
            month: '2026-12',
            items: [
              {
                id: 'b-1',
                categoryId: 'cat-food',
                categoryName: 'Alimentación',
                amount: 200,
                spent: 50,
                remaining: 150,
              },
            ],
            totalBudgeted: 200,
            totalSpent: 50,
            totalRemaining: 150,
          })
        }
        if (url === '/api/savings') {
          return ok({ account: accounts[2], balance: 100, movements: [savingsMovement] })
        }
        if (url.startsWith('/api/debts/analysis')) return ok(debtAnalysisFixture)
        if (url.startsWith('/api/debts')) return ok(debtFixtures)
        if (url === '/api/savings/entries' || url === '/api/savings/withdrawals') {
          return ok(savingsMovement)
        }
        if (url.startsWith('/api/savings-goals')) return ok(savingsGoals)
        if (url.startsWith('/api/recurring-rules')) return ok(recurringRules)
        if (url.startsWith('/api/calendar')) {
          return ok({
            events: calendarEvents,
            fixedTotal: 575,
            debtTotal: 647.87,
            monthlyCommitment: 1222.87,
          })
        }
        if (url.startsWith('/api/reports/summary')) {
          return ok({
            month: '2026-12',
            totalExpenses: 50,
            totalIncome: 100,
            net: 50,
            totalPreviousExpenses: 20,
            categories: [
              {
                categoryId: 'cat-food',
                categoryName: 'Alimentación',
                amount: 50,
                previousAmount: 20,
                variation: 30,
              },
            ],
          })
        }
        if (url.startsWith('/api/reports/evolution')) {
          return ok({
            items: [
              { month: '2026-11', expenses: 20, income: 0, net: -20 },
              { month: '2026-12', expenses: 50, income: 100, net: 50 },
            ],
          })
        }
        if (url.startsWith('/api/reports/cards')) {
          return ok({
            month: '2026-12',
            items: [
              {
                accountId: 'card-1',
                name: 'BAC',
                debt: 50,
                creditLimit: 500,
                availableCredit: 450,
                charges: 50,
                payments: 0,
              },
            ],
            totalDebt: 50,
            totalCreditLimit: 500,
            totalAvailableCredit: 450,
            totalCharges: 50,
            totalPayments: 0,
          })
        }
        return ok({})
      }),
    )
  })

  it('renders every section with loaded data', async () => {
    render(<App />)
    await screen.findByRole('heading', { name: 'Movimientos', level: 2 })
    expect((await screen.findAllByText('Alimentación')).length).toBeGreaterThan(0)
    expect(screen.getByText('50,00 US$')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Presupuesto' }))
    await screen.findByRole('heading', { name: 'Presupuesto', level: 2 })
    expect(await screen.findByText('Quedan 150,00 US$')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Tarjetas' }))
    await screen.findByRole('heading', { name: 'Tarjetas', level: 2 })
    expect(await screen.findByText('Deuda actual')).toBeInTheDocument()
    expect(screen.getAllByText('50,00 US$').length).toBeGreaterThan(0)

    fireEvent.click(screen.getByRole('link', { name: 'Deudas' }))
    await screen.findByRole('heading', { name: 'Deudas', level: 2 })
    expect(await screen.findByText('Análisis bola de nieve')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Ahorro' }))
    await screen.findByRole('heading', { name: 'Ahorro', level: 2 })
    await waitFor(() => expect(screen.getAllByText('100,00 US$').length).toBeGreaterThan(0))
    expect(await screen.findByText('Viaje')).toBeInTheDocument()
    expect(await screen.findByText(/Faltan 400,00 US\$/)).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Calendario' }))
    await screen.findByRole('heading', { name: 'Calendario de pagos' })
    expect((await screen.findAllByText(/1222,87 US\$/)).length).toBeGreaterThan(0)
    expect((await screen.findAllByText(/Pago BAC/)).length).toBeGreaterThan(0)
    expect(await screen.findByText('Reglas recurrentes')).toBeInTheDocument()
    expect((await screen.findAllByText('Gasolina')).length).toBeGreaterThan(0)

    fireEvent.click(screen.getByRole('link', { name: 'Reportes' }))
    await screen.findByRole('heading', { name: 'Reportes', level: 2 })
    expect((await screen.findAllByText('Alimentación')).length).toBeGreaterThan(0)
    expect(screen.getByText('Evolución mensual')).toBeInTheDocument()
    expect(screen.getAllByText('BAC').length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: 'Exportar CSV' })).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Configuración' }))
    await screen.findByRole('heading', { name: 'Configuración', level: 2 })
    expect((await screen.findAllByText('Banco')).length).toBeGreaterThan(0)
    expect(screen.getByRole('heading', { name: 'Categorías' })).toBeInTheDocument()
  })

  it('edits per-day gasoline amounts with discount and sends net totals', async () => {
    window.history.pushState({}, '', '/calendario')
    render(<App />)
    await screen.findByRole('heading', { name: 'Calendario de pagos' })
    fireEvent.click(await screen.findByText('Reglas recurrentes'))
    const scheduleText = await screen.findByText(/Días 9, 20, 25 · montos por día/)
    const ruleRow = scheduleText.closest('li')
    expect(ruleRow).not.toBeNull()
    fireEvent.click(within(ruleRow as HTMLElement).getByRole('button', { name: 'Editar' }))

    expect(await screen.findByText('Editar regla')).toBeInTheDocument()
    expect(
      screen.getByRole('checkbox', { name: 'Montos distintos por día (con descuento)' }),
    ).toBeChecked()
    expect(screen.getByLabelText('Gasto de fila 1 (US$)')).toHaveValue(35)
    expect(screen.getByLabelText('Descuento de fila 1 (US$)')).toHaveValue(2.1)
    expect(screen.getByLabelText('Día de fila 3')).toHaveValue(25)
    expect(screen.getByText('30,00 US$')).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Descuento de fila 1 (US$)'), {
      target: { value: '3' },
    })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar regla' }))

    await waitFor(() => {
      const fetchMock = globalThis.fetch as unknown as ReturnType<typeof vi.fn>
      const call = fetchMock.mock.calls.find(
        ([input, init]) =>
          String(input) === '/api/recurring-rules/rule-1' &&
          (init as RequestInit | undefined)?.method === 'PUT',
      )
      expect(call).toBeTruthy()
      const body = JSON.parse(String((call![1] as RequestInit).body))
      expect(body).toMatchObject({
        amount: 98,
        days: [9, 20, 25],
        dayAmounts: [
          { day: 9, grossAmount: 35, discount: 3 },
          { day: 20, grossAmount: 40, discount: 4 },
          { day: 25, grossAmount: 40, discount: 10 },
        ],
      })
    })
  })

  it('records a savings entry applied to the single active goal without asking for an account', async () => {
    window.history.pushState({}, '', '/movimientos')
    render(<App />)
    await screen.findByRole('heading', { name: 'Movimientos', level: 2 })
    fireEvent.click(screen.getByRole('link', { name: 'Ahorro' }))
    await screen.findByRole('heading', { name: 'Ahorro', level: 2 })
    fireEvent.click(screen.getByRole('button', { name: 'Entrada' }))

    expect(screen.queryByLabelText('Desde cuenta')).not.toBeInTheDocument()
    expect(screen.getByText(/Se aplicará automáticamente a la meta «Viaje»/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Aportar' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Retirar' })).not.toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '75' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar entrada' }))

    await waitFor(() => {
      const fetchMock = globalThis.fetch as unknown as ReturnType<typeof vi.fn>
      const call = fetchMock.mock.calls.find(([input]) => String(input) === '/api/savings/entries')
      expect(call).toBeTruthy()
      const body = JSON.parse(String((call![1] as RequestInit).body))
      expect(body).toMatchObject({ amount: 75, goalId: 'goal-1' })
      expect(body).not.toHaveProperty('fromAccountId')
      expect(body).not.toHaveProperty('toAccountId')
    })
  })
})
