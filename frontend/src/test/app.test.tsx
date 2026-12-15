import { fireEvent, render, screen, waitFor } from '@testing-library/react'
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
  type: 'transfer',
  amount: 100,
  fromAccountId: 'bank-1',
  fromAccountName: 'Banco',
  toAccountId: 'savings-1',
  toAccountName: 'Ahorro',
  categoryId: null,
  categoryName: null,
}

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

    fireEvent.click(screen.getByRole('link', { name: 'Ahorro' }))
    await screen.findByRole('heading', { name: 'Ahorro', level: 2 })
    await waitFor(() => expect(screen.getAllByText('100,00 US$').length).toBeGreaterThan(0))

    fireEvent.click(screen.getByRole('link', { name: 'Calendario' }))
    await screen.findByRole('heading', { name: 'Calendario de pagos' })
    expect(screen.getAllByText(/1222,87 US\$/).length).toBeGreaterThan(0)
    expect(screen.getAllByText(/Pago BAC/).length).toBeGreaterThan(0)

    fireEvent.click(screen.getByRole('link', { name: 'Configuración' }))
    await screen.findByRole('heading', { name: 'Configuración', level: 2 })
    expect((await screen.findAllByText('Banco')).length).toBeGreaterThan(0)
    expect(screen.getByRole('heading', { name: 'Categorías' })).toBeInTheDocument()
  })
})
