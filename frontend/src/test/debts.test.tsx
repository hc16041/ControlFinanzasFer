import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import { Debts } from '../pages/Debts'

const debts = [
  {
    id: 'debt-1',
    name: 'Préstamo A',
    kind: 'normal',
    annualRate: 36.5,
    balance: 1000,
    balanceDate: '2026-11-01',
    monthlyPayment: 100,
    dueDay: 15,
    accountId: null,
    accountName: null,
    isArchived: false,
    capitalBalance: 900,
    accruedInterest: 12.6,
    totalBalance: 912.6,
    payments: [
      {
        id: 'pay-1',
        amount: 130,
        date: '2026-12-01',
        note: 'abono extra',
        interestApplied: 30,
        capitalApplied: 100,
        unapplied: 0,
        capitalAfter: 900,
        interestAfter: 0,
        createdAt: '2026-12-01T12:00:00Z',
      },
    ],
  },
  {
    id: 'debt-2',
    name: 'Tarjeta B',
    kind: 'card',
    annualRate: null,
    balance: 500,
    balanceDate: '2026-12-15',
    monthlyPayment: 0,
    dueDay: 16,
    accountId: null,
    accountName: null,
    isArchived: false,
    capitalBalance: 500,
    accruedInterest: 0,
    totalBalance: 500,
    payments: [],
  },
]

function makeAnalysis(extraMonthly = 0) {
  return {
    asOfDate: '2026-12-15',
    extraMonthly,
    totalBalance: 1412.6,
    totalMonthlyPayment: 100,
    snowball: [
      {
        rank: 1,
        id: 'debt-2',
        name: 'Tarjeta B',
        kind: 'card',
        annualRate: null,
        capitalBalance: 500,
        accruedInterest: 0,
        totalBalance: 500,
        monthlyPayment: 0,
        dueDay: 16,
        payoffMonth: null,
        payoffDate: null,
      },
      {
        rank: 2,
        id: 'debt-1',
        name: 'Préstamo A',
        kind: 'normal',
        annualRate: 36.5,
        capitalBalance: 900,
        accruedInterest: 12.6,
        totalBalance: 912.6,
        monthlyPayment: 100,
        dueDay: 15,
        payoffMonth: 12,
        payoffDate: '2027-12-15',
      },
    ],
    projection: {
      months: 12,
      payoffDate: '2027-12-15',
      totalInterest: 180,
      totalPaid: 1592.6,
      nonAmortizing: false,
    },
    baseline: {
      months: 18,
      payoffDate: '2028-06-15',
      totalInterest: 320,
      totalPaid: 1732.6,
      nonAmortizing: false,
    },
  }
}

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('Debts page', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  function mockApi() {
    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      const method = init?.method ?? 'GET'
      if (url.startsWith('/api/debts/analysis')) {
        const extra = Number(new URL(url, 'http://localhost').searchParams.get('extraMonthly') ?? 0)
        return ok(makeAnalysis(extra))
      }
      if (url === '/api/debts/debt-1/payments' && method === 'POST') {
        const body = JSON.parse(String(init?.body))
        return ok({
          debt: { ...debts[0], capitalBalance: 800, totalBalance: 800 },
          payment: {
            id: 'pay-2',
            amount: body.amount,
            date: body.date,
            note: null,
            interestApplied: 12.6,
            capitalApplied: 87.4,
            unapplied: 0,
            capitalAfter: 800,
            interestAfter: 0,
            createdAt: '2026-12-15T12:00:00Z',
          },
        })
      }
      if (url.startsWith('/api/debts')) return ok(debts)
      return ok({})
    })
    vi.stubGlobal('fetch', fetchMock)
    return fetchMock
  }

  it('renders the snowball analysis and debt payment breakdown', async () => {
    mockApi()
    render(
      <ToastProvider>
        <Debts />
      </ToastProvider>,
    )

    await screen.findByText('Análisis bola de nieve')
    expect(screen.getAllByText('Tarjeta B').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Préstamo A').length).toBeGreaterThan(0)
    expect(screen.getAllByText(/Tasa pendiente/).length).toBeGreaterThan(0)
    expect(screen.getAllByText(/Interés 30,00 US\$ · Capital 100,00 US\$/).length).toBeGreaterThan(0)
    expect(screen.getByText(/Liquidarías en 12 meses/)).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Pago extra mensual (US$)'), { target: { value: '100' } })
    fireEvent.click(screen.getByRole('button', { name: 'Recalcular' }))
    await waitFor(() => {
      const fetchMock = globalThis.fetch as unknown as ReturnType<typeof vi.fn>
      expect(
        fetchMock.mock.calls.some(([input]) =>
          String(input).includes('/api/debts/analysis?extraMonthly=100'),
        ),
      ).toBe(true)
    })
  })

  it('adds an additional payment and recalculates the debt', async () => {
    const fetchMock = mockApi()
    render(
      <ToastProvider>
        <Debts />
      </ToastProvider>,
    )
    await screen.findByText('Análisis bola de nieve')
    const debtList = screen.getByText('Tus deudas').closest('section') as HTMLElement
    const paymentButtons = within(debtList).getAllByRole('button', { name: 'Pago adicional' })
    fireEvent.click(paymentButtons[0])

    expect(await screen.findByRole('dialog', { name: /Pago adicional · Préstamo A/ })).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '150' } })
    fireEvent.click(screen.getByRole('button', { name: 'Aplicar pago' }))

    await waitFor(() => {
      const call = fetchMock.mock.calls.find(
        ([input, init]) =>
          String(input) === '/api/debts/debt-1/payments' &&
          (init as RequestInit | undefined)?.method === 'POST',
      )
      expect(call).toBeTruthy()
      const body = JSON.parse(String((call![1] as RequestInit).body))
      expect(body).toMatchObject({ amount: 150 })
    })
    expect(await screen.findByText(/Pago aplicado: 12,60 US\$ a intereses y 87,40 US\$ a capital/)).toBeInTheDocument()
  })
})
