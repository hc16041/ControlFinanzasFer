import { fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from '../App'

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('Offline startup', () => {
  beforeEach(() => {
    localStorage.clear()
    window.history.pushState({}, '', '/movimientos')
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('shows a clear offline state on network failure and recovers when online', async () => {
    let authenticated = false
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input)
        if (url === '/api/auth/me') {
          if (!authenticated) throw new TypeError('Failed to fetch')
          return ok({ email: 'owner@example.test' })
        }
        if (url.startsWith('/api/accounts') || url.startsWith('/api/categories')) return ok([])
        if (url.startsWith('/api/transactions')) {
          return ok({ items: [], totalExpenses: 0, totalIncome: 0 })
        }
        return ok({})
      }),
    )

    render(<App />)

    expect(await screen.findByRole('heading', { name: 'Sin conexión' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Reintentar' })).toBeInTheDocument()

    authenticated = true
    window.dispatchEvent(new Event('online'))

    expect(await screen.findByRole('heading', { name: 'Movimientos', level: 2 })).toBeInTheDocument()
  })

  it('retries from the offline state button', async () => {
    let authenticated = false
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input)
        if (url === '/api/auth/me') {
          if (!authenticated) throw new TypeError('Failed to fetch')
          return ok({ email: 'owner@example.test' })
        }
        if (url.startsWith('/api/accounts') || url.startsWith('/api/categories')) return ok([])
        if (url.startsWith('/api/transactions')) {
          return ok({ items: [], totalExpenses: 0, totalIncome: 0 })
        }
        return ok({})
      }),
    )

    render(<App />)
    await screen.findByRole('heading', { name: 'Sin conexión' })

    authenticated = true
    fireEvent.click(screen.getByRole('button', { name: 'Reintentar' }))

    expect(await screen.findByRole('heading', { name: 'Movimientos', level: 2 })).toBeInTheDocument()
  })
})
