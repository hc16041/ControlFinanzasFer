import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Account, CalendarEvent, SavingsGoal } from '../api/client'
import { PayEventModal } from '../pages/Calendar'

const accounts: Account[] = [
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
]

function makeGoal(id: string, name: string): SavingsGoal {
  return {
    id,
    name,
    targetAmount: 500,
    targetDate: null,
    savedAmount: 100,
    remaining: 400,
    progress: 0.2,
    isArchived: false,
    movements: [],
  }
}

const savingsEvent: CalendarEvent = {
  date: '2026-12-30',
  type: 'expense',
  name: 'Ahorro Empresarial',
  amount: 50,
  detail: 'Ahorro',
  recurringRuleId: 'rule-2',
  categoryId: 'cat-savings',
  defaultAccountId: null,
  cardAccountId: null,
  paid: false,
  paidTransactionId: null,
}

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('PayEventModal for savings-category rules', () => {
  beforeEach(() => {
    vi.restoreAllMocks()
  })

  it('hides the source account and sends the single active goal without duplication hint', async () => {
    const onSaved = vi.fn()
    const fetchMock = vi.fn().mockResolvedValue(ok({ id: 'tx-1', type: 'savings', amount: 50 }))
    vi.stubGlobal('fetch', fetchMock)

    render(
      <PayEventModal
        event={savingsEvent}
        accounts={accounts}
        goals={[makeGoal('goal-1', 'Ahorro Por Inercia')]}
        isSavings
        onClose={vi.fn()}
        onSaved={onSaved}
      />,
    )

    expect(screen.queryByLabelText('Cuenta de origen')).not.toBeInTheDocument()
    expect(
      screen.getByText(/Se aplicará automáticamente a la meta «Ahorro Por Inercia»/),
    ).toBeInTheDocument()
    expect(screen.getByText(/Si ya existe un ahorro registrado en esa fecha, se vincula sin duplicarlo/)).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Registrar pago' }))

    await waitFor(() => expect(onSaved).toHaveBeenCalled())
    const call = fetchMock.mock.calls.find(([input]) => String(input) === '/api/calendar/pay')
    expect(call).toBeTruthy()
    const body = JSON.parse(String((call![1] as RequestInit).body))
    expect(body).toMatchObject({
      recurringRuleId: 'rule-2',
      occurrenceDate: '2026-12-30',
      amount: 50,
      goalId: 'goal-1',
    })
    expect(body).not.toHaveProperty('fromAccountId')
  })

  it('requires choosing a goal when multiple active goals exist', async () => {
    const onSaved = vi.fn()
    const fetchMock = vi.fn().mockResolvedValue(ok({ id: 'tx-1', type: 'savings', amount: 50 }))
    vi.stubGlobal('fetch', fetchMock)

    render(
      <PayEventModal
        event={savingsEvent}
        accounts={accounts}
        goals={[makeGoal('goal-1', 'Viaje'), makeGoal('goal-2', 'Emergencias')]}
        isSavings
        onClose={vi.fn()}
        onSaved={onSaved}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Registrar pago' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Elige la meta de ahorro.')
    expect(fetchMock).not.toHaveBeenCalled()

    fireEvent.change(screen.getByLabelText('Meta de ahorro'), { target: { value: 'goal-2' } })
    fireEvent.click(screen.getByRole('button', { name: 'Registrar pago' }))

    await waitFor(() => expect(onSaved).toHaveBeenCalled())
    const call = fetchMock.mock.calls.find(([input]) => String(input) === '/api/calendar/pay')
    const body = JSON.parse(String((call![1] as RequestInit).body))
    expect(body).toMatchObject({ goalId: 'goal-2' })
  })

  it('keeps the required source account for non-savings rules', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    render(
      <PayEventModal
        event={{ ...savingsEvent, name: 'Internet', detail: 'Servicios', categoryId: 'cat-services' }}
        accounts={[]}
        goals={[makeGoal('goal-1', 'Viaje')]}
        isSavings={false}
        onClose={vi.fn()}
        onSaved={vi.fn()}
      />,
    )

    expect(screen.getByLabelText('Cuenta de origen')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Registrar pago' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Elige una cuenta de origen.')
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
