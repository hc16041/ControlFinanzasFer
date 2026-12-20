import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import { Purchases } from '../pages/Purchases'

interface MockPurchase {
  id: string
  cardId: string
  cardName: string
  category: string
  amount: number
  returnRate: number
  savings: number
  capAmount: number
  countsTowardCap: boolean
  date: string
  note: string | null
  createdAt: string
}

const CARD_NAMES: Record<string, string> = {
  niu: 'Niu de crédito',
  emma: 'Emma Credicomer',
  bac: 'BAC Economía Gold',
  uno: 'UNO Cuscatlán',
  one: 'One Atlántida',
  agricola_platinum: 'Banco Agrícola Platinum (Visa)',
  agricola_gold: 'Banco Agrícola Gold',
}

function json(data: unknown, status = 200): Response {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

function makeCaps() {
  return [
    { cardId: 'niu', name: 'Niu de crédito', accumulated: 10, limit: 35, remaining: 25, topped: false },
    { cardId: 'bac', name: 'BAC Economía Gold', accumulated: 0, limit: 35, remaining: 35, topped: false },
    { cardId: 'emma', name: 'Emma Credicomer', accumulated: 0, limit: 20, remaining: 20, topped: false },
  ]
}

describe('Compras page', () => {
  let purchases: MockPurchase[]
  let caps: ReturnType<typeof makeCaps>
  let postBody: Record<string, unknown> | null
  let fetchMock: ReturnType<typeof vi.fn>

  function installFetch(initialPurchases: MockPurchase[] = []) {
    purchases = [...initialPurchases]
    caps = makeCaps()
    postBody = null
    fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      const method = init?.method ?? 'GET'

      if (url.startsWith('/api/purchases?') && method === 'GET') {
        const month = new URL(url, 'https://example.test').searchParams.get('month') ?? '2026-12'
        return json({ month, purchases, caps })
      }

      if (url === '/api/purchases' && method === 'POST') {
        const body = JSON.parse(String(init?.body)) as Record<string, unknown>
        postBody = body
        const cardId = String(body.cardId)
        const purchase: MockPurchase = {
          id: `pur-${purchases.length + 1}`,
          cardId,
          cardName: CARD_NAMES[cardId] ?? cardId,
          category: String(body.category),
          amount: Number(body.amount),
          returnRate: Number(body.returnRate),
          savings: Number(body.savings),
          capAmount: body.countsTowardCap ? Number(body.savings) : 0,
          countsTowardCap: Boolean(body.countsTowardCap),
          date: String(body.date),
          note: typeof body.note === 'string' ? body.note : null,
          createdAt: '2026-12-10T12:00:00Z',
        }
        purchases = [purchase, ...purchases]
        if (purchase.countsTowardCap) {
          caps = caps.map((cap) => {
            if (cap.cardId !== cardId) return cap
            const accumulated = Math.min(cap.limit, cap.accumulated + purchase.savings)
            return {
              ...cap,
              accumulated,
              remaining: Math.max(0, cap.limit - accumulated),
              topped: accumulated >= cap.limit,
            }
          })
        }
        return json(purchase, 201)
      }

      if (url === '/api/purchases/reset' && method === 'POST') {
        const deleted = purchases.length
        purchases = []
        caps = makeCaps().map((cap) => ({
          ...cap,
          accumulated: cap.cardId === 'niu' ? 0 : cap.accumulated,
          remaining: cap.limit,
          topped: false,
        }))
        return json({ deleted })
      }

      if (url.startsWith('/api/purchases/') && method === 'DELETE') {
        const id = url.split('/').pop()
        purchases = purchases.filter((purchase) => purchase.id !== id)
        return new Response(null, { status: 204 })
      }

      throw new Error(`Unexpected fetch ${method} ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
  }

  beforeEach(() => {
    installFetch()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('muestra días de oro, topes, recomendador y registra una compra', async () => {
    render(
      <ToastProvider>
        <Purchases />
      </ToastProvider>,
    )

    await screen.findByRole('heading', { name: 'Compras', level: 2 })
    expect(screen.getByRole('heading', { name: 'Días de Oro' })).toBeInTheDocument()

    const capsPanel = screen.getByRole('region', { name: 'Topes mensuales' })
    await within(capsPanel).findByText('10,00 US$ / 35,00 US$')
    expect(within(capsPanel).getByText('Niu de crédito')).toBeInTheDocument()

    const result = screen.getByRole('article', { name: 'Resultado de la compra' })
    expect(within(result).getByText(/Ingresá un monto/i)).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'supermercado' } })
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '50' } })
    fireEvent.change(screen.getByLabelText('Fecha'), { target: { value: '2026-12-20' } })

    expect(within(result).getByText('Emma Credicomer')).toBeInTheDocument()
    expect(within(result).getByText('20%')).toBeInTheDocument()
    expect(within(result).getByText('10,00 US$')).toBeInTheDocument()
    expect(within(result).getByText(/20% de descuento en supermercados/i)).toBeInTheDocument()
    expect(within(result).getByText(/BAC Economía Gold/)).toBeInTheDocument()

    expect(screen.getByText('Catálogo de tarjetas y reglas')).toBeInTheDocument()

    fireEvent.click(within(result).getByRole('button', { name: 'Registrar esta compra' }))

    await waitFor(() => expect(postBody).not.toBeNull())
    expect(postBody).toMatchObject({
      cardId: 'emma',
      category: 'supermercado',
      amount: 50,
      returnRate: 20,
      savings: 10,
      countsTowardCap: false,
      date: '2026-12-20',
    })
    expect(postBody?.note).toContain('20% de descuento en supermercados')

    expect(await screen.findByText('Compra registrada.')).toBeInTheDocument()
    const history = await screen.findByRole('list', { name: 'Compras registradas del mes' })
    expect(within(history).getByText('Emma Credicomer')).toBeInTheDocument()
  })

  it('muestra el checkbox de cargo automático solo en Servicios Básicos y cambia la recomendación', async () => {
    render(
      <ToastProvider>
        <Purchases />
      </ToastProvider>,
    )
    await screen.findByRole('heading', { name: 'Compras', level: 2 })

    const autoCheckboxName = '¿Es pago en cargo automático?'
    expect(screen.queryByRole('checkbox', { name: autoCheckboxName })).not.toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'servicios' } })
    const checkbox = screen.getByRole('checkbox', { name: autoCheckboxName })
    fireEvent.change(screen.getByLabelText('Monto (US$)'), { target: { value: '100' } })
    fireEvent.change(screen.getByLabelText('Fecha'), { target: { value: '2026-12-10' } })

    const result = screen.getByRole('article', { name: 'Resultado de la compra' })
    fireEvent.click(checkbox)
    expect(within(result).getByText('BAC Economía Gold')).toBeInTheDocument()
    expect(within(result).getByText('3%')).toBeInTheDocument()
    expect(within(result).getByText('3,00 US$')).toBeInTheDocument()

    fireEvent.click(checkbox)
    expect(within(result).getByText('Emma Credicomer')).toBeInTheDocument()
    expect(within(result).getByText('2%')).toBeInTheDocument()
    expect(within(result).getByText(/cargo automático/i)).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'online' } })
    expect(screen.queryByRole('checkbox', { name: autoCheckboxName })).not.toBeInTheDocument()
  })

  it('permite reiniciar el mes con confirmación', async () => {
    installFetch([
      {
        id: 'pur-1',
        cardId: 'bac',
        cardName: 'BAC Economía Gold',
        category: 'supermercado',
        amount: 100,
        returnRate: 5,
        savings: 5,
        capAmount: 5,
        countsTowardCap: true,
        date: '2026-12-10',
        note: '5% de CashBAC en supermercados.',
        createdAt: '2026-12-10T12:00:00Z',
      },
    ])

    render(
      <ToastProvider>
        <Purchases />
      </ToastProvider>,
    )
    await screen.findByRole('heading', { name: 'Compras', level: 2 })
    const history = await screen.findByRole('list', { name: 'Compras registradas del mes' })
    expect(within(history).getByText('BAC Economía Gold')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Reiniciar mes' }))
    const dialog = screen.getByRole('dialog', { name: 'Reiniciar mes' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Reiniciar' }))

    await waitFor(() =>
      expect(fetchMock).toHaveBeenCalledWith(
        '/api/purchases/reset',
        expect.objectContaining({ method: 'POST' }),
      ),
    )
    await screen.findByText('No hay compras registradas este mes.')
    expect(screen.getByText('Mes reiniciado.')).toBeInTheDocument()
  })
})
