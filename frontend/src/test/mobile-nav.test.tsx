import { fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../App'

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

const savingsAccount = {
  id: 'savings-1',
  name: 'Ahorro',
  type: 'savings',
  balance: 0,
  creditLimit: null,
  cutoffDay: null,
  dueDay: null,
  isArchived: false,
  debt: null,
  availableCredit: null,
  nextCutoffDate: null,
  nextDueDate: null,
}

describe('Mobile navigation', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'matchMedia',
      vi.fn().mockImplementation((query: string) => ({
        matches: true,
        media: query,
        onchange: null,
        addEventListener: vi.fn(),
        removeEventListener: vi.fn(),
        addListener: vi.fn(),
        removeListener: vi.fn(),
        dispatchEvent: vi.fn(),
      })),
    )
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input)
        if (url === '/api/auth/me') return ok({ email: 'owner@example.test' })
        if (url.startsWith('/api/accounts')) return ok([])
        if (url.startsWith('/api/categories')) return ok([])
        if (url.startsWith('/api/transactions')) {
          return ok({ items: [], totalExpenses: 0, totalIncome: 0 })
        }
        if (url.startsWith('/api/budgets')) {
          return ok({
            month: '2026-12',
            items: [],
            totalBudgeted: 0,
            totalSpent: 0,
            totalRemaining: 0,
          })
        }
        if (url === '/api/savings') return ok({ account: savingsAccount, balance: 0, movements: [] })
        if (url.startsWith('/api/savings-goals')) return ok([])
        if (url.startsWith('/api/debts/analysis')) {
          return ok({
            asOfDate: '2026-12-16',
            extraMonthly: 0,
            totalBalance: 0,
            totalMonthlyPayment: 0,
            snowball: [],
            projection: { months: 0, payoffDate: '2026-12-16', totalInterest: 0, totalPaid: 0, nonAmortizing: false },
            baseline: { months: 0, payoffDate: '2026-12-16', totalInterest: 0, totalPaid: 0, nonAmortizing: false },
          })
        }
        if (url.startsWith('/api/debts')) return ok([])
        if (url.startsWith('/api/recurring-rules')) return ok([])
        if (url.startsWith('/api/calendar')) {
          return ok({ events: [], fixedTotal: 0, debtTotal: 0, monthlyCommitment: 0 })
        }
        return ok({})
      }),
    )
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('shows bottom tabs with grouped Más sheet and keeps Más active for hidden sections', async () => {
    window.history.pushState({}, '', '/movimientos')
    render(<App />)
    await screen.findByRole('heading', { name: 'Movimientos', level: 2 })

    expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()
    const tabbar = screen.getByRole('navigation', { name: 'Secciones principales' })
    expect(within(tabbar).getByRole('link', { name: 'Movimientos' })).toBeInTheDocument()
    expect(within(tabbar).getByRole('link', { name: 'Tarjetas' })).toBeInTheDocument()
    expect(within(tabbar).getByRole('link', { name: 'Deudas' })).toBeInTheDocument()
    expect(within(tabbar).getByRole('link', { name: 'Calendario' })).toBeInTheDocument()
    const moreButton = within(tabbar).getByRole('button', { name: 'Más' })
    expect(moreButton).toHaveAttribute('aria-expanded', 'false')

    fireEvent.click(moreButton)
    expect(moreButton).toHaveAttribute('aria-expanded', 'true')
    const dialog = screen.getByRole('dialog', { name: 'Más secciones' })
    expect(within(dialog).getByText('Planificación')).toBeInTheDocument()
    expect(within(dialog).getByText('Sistema')).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Compras' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Presupuesto' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Ahorro' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Reportes' })).toBeInTheDocument()
    expect(within(dialog).getByRole('link', { name: 'Configuración' })).toBeInTheDocument()

    fireEvent.click(within(dialog).getByRole('link', { name: 'Ahorro' }))
    await screen.findByRole('heading', { name: 'Ahorro', level: 2 })
    expect(screen.queryByRole('dialog', { name: 'Más secciones' })).not.toBeInTheDocument()
    expect(within(tabbar).getByRole('button', { name: 'Más' })).toHaveAttribute('aria-current', 'page')
  })
})
