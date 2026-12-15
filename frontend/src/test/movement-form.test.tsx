import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Account, Category, Transaction } from '../api/client'
import { MovementForm } from '../components/MovementForm'

const accounts: Account[] = [
  {
    id: 'card-1',
    name: 'BAC',
    type: 'card',
    balance: -100,
    creditLimit: 500,
    cutoffDay: 3,
    dueDay: 25,
    isArchived: false,
    debt: 100,
    availableCredit: 400,
    nextCutoffDate: '2027-01-03',
    nextDueDate: '2026-12-25',
  },
  {
    id: 'bank-1',
    name: 'Banco',
    type: 'bank',
    balance: 1000,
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

const categories: Category[] = [
  { id: 'cat-food', name: 'Comida', kind: 'expense', isArchived: false },
  { id: 'cat-salary', name: 'Salario', kind: 'income', isArchived: false },
]

function makeTransaction(overrides: Partial<Transaction> = {}): Transaction {
  return {
    id: 'tx-1',
    type: 'expense',
    amount: 50,
    date: '2026-12-15',
    fromAccountId: 'card-1',
    fromAccountName: 'BAC',
    toAccountId: null,
    toAccountName: null,
    categoryId: 'cat-food',
    categoryName: 'Comida',
    note: null,
    createdAt: '2026-12-15T12:00:00Z',
    ...overrides,
  }
}

describe('MovementForm', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.restoreAllMocks()
  })

  it('creates an expense on a card and sends the expected payload', async () => {
    const onSaved = vi.fn()
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify(makeTransaction()), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
    vi.stubGlobal('fetch', fetchMock)

    render(<MovementForm accounts={accounts} categories={categories} onSaved={onSaved} />)

    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '50' } })
    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'cat-food' } })
    fireEvent.change(screen.getByLabelText('Cuenta o tarjeta'), { target: { value: 'card-1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar movimiento' }))

    await waitFor(() => expect(onSaved).toHaveBeenCalledWith(makeTransaction()))
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/transactions',
      expect.objectContaining({ method: 'POST' }),
    )
    const requestInit = fetchMock.mock.calls[0][1] as RequestInit
    const body = JSON.parse(String(requestInit.body))
    expect(body).toMatchObject({
      type: 'expense',
      amount: 50,
      fromAccountId: 'card-1',
      categoryId: 'cat-food',
      toAccountId: null,
    })
    expect(typeof body.date).toBe('string')
    expect((screen.getByLabelText('Monto (US$)') as HTMLInputElement).value).toBe('')
  })

  it('shows the API message in Spanish when the request fails', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ code: 'INVALID_AMOUNT', message: 'El monto debe ser mayor que cero.' }), {
        status: 400,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
    vi.stubGlobal('fetch', fetchMock)

    render(<MovementForm accounts={accounts} categories={categories} onSaved={vi.fn()} />)
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'cat-food' } })
    fireEvent.change(screen.getByLabelText('Cuenta o tarjeta'), { target: { value: 'card-1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar movimiento' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('El monto debe ser mayor que cero.')
  })

  it('validates missing category before calling the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    render(<MovementForm accounts={accounts} categories={categories} onSaved={vi.fn()} />)
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText('Cuenta o tarjeta'), { target: { value: 'card-1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar movimiento' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Elige una categoría.')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('edits a savings movement preserving its savings-side account', async () => {
    const savingsAccount: Account = {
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
    }
    const movement = makeTransaction({
      id: 'tx-savings',
      type: 'savings',
      amount: 100,
      fromAccountId: null,
      fromAccountName: null,
      toAccountId: 'savings-1',
      toAccountName: 'Ahorro',
      categoryId: null,
      categoryName: null,
      note: 'ahorro del mes',
    })
    const onSaved = vi.fn()
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ ...movement, amount: 120 }), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
    vi.stubGlobal('fetch', fetchMock)

    render(
      <MovementForm
        accounts={[...accounts, savingsAccount]}
        categories={categories}
        editing={movement}
        onSaved={onSaved}
      />,
    )
    expect(screen.getByText('Ahorro')).toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '120' } })
    fireEvent.click(screen.getByRole('button', { name: 'Guardar cambios' }))

    await waitFor(() => expect(onSaved).toHaveBeenCalled())
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/transactions/tx-savings',
      expect.objectContaining({ method: 'PUT' }),
    )
    const requestInit = fetchMock.mock.calls[0][1] as RequestInit
    expect(JSON.parse(String(requestInit.body))).toMatchObject({
      type: 'savings',
      amount: 120,
      fromAccountId: null,
      toAccountId: 'savings-1',
      categoryId: null,
    })
  })
})
