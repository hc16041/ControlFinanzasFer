import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import { PushNotificationsCard } from '../components/PushNotificationsCard'
import { urlBase64ToUint8Array } from '../lib/push'

function ok(data: unknown): Response {
  return new Response(JSON.stringify(data), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('Push notifications', () => {
  beforeEach(() => {
    localStorage.clear()
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    Reflect.deleteProperty(navigator, 'serviceWorker')
  })

  it('converts URL-safe base64 VAPID keys to bytes', () => {
    expect(Array.from(urlBase64ToUint8Array('AQID'))).toEqual([1, 2, 3])
    expect(Array.from(urlBase64ToUint8Array('-_8'))).toEqual([251, 255])
  })

  it('activates, tests and deactivates a browser push subscription', async () => {
    const subscription = {
      endpoint: 'https://push.example.test/sub/1',
      toJSON: () => ({
        endpoint: 'https://push.example.test/sub/1',
        keys: { p256dh: 'p256dh-key', auth: 'auth-key' },
      }),
      unsubscribe: vi.fn().mockResolvedValue(true),
    }
    const pushManager = {
      getSubscription: vi.fn().mockResolvedValue(null),
      subscribe: vi.fn().mockResolvedValue(subscription),
    }
    const registration = { pushManager }
    Object.defineProperty(navigator, 'serviceWorker', {
      configurable: true,
      value: {
        getRegistration: vi.fn().mockResolvedValue(registration),
        ready: Promise.resolve(registration),
      },
    })
    vi.stubGlobal('PushManager', function PushManager() {})
    vi.stubGlobal('Notification', {
      permission: 'default',
      requestPermission: vi.fn().mockResolvedValue('granted'),
    })
    const fetchMock = vi.fn(async (input: RequestInfo | URL, _init?: RequestInit) => {
      const url = String(input)
      if (url === '/api/notifications/config') {
        return ok({ enabled: true, publicKey: 'AQID', hour: 9 })
      }
      if (url === '/api/notifications/subscriptions' || url === '/api/notifications/unsubscribe') {
        return new Response(null, { status: 204 })
      }
      if (url === '/api/notifications/test') {
        return ok({ sent: 1, expired: 0, failed: 0 })
      }
      return ok({})
    })
    vi.stubGlobal('fetch', fetchMock)

    render(
      <ToastProvider>
        <PushNotificationsCard />
      </ToastProvider>,
    )

    expect(await screen.findByText(/Se envían un día antes a las 09:00/)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Activar notificaciones' }))

    expect(await screen.findByRole('button', { name: 'Enviar prueba' })).toBeInTheDocument()
    expect(await screen.findByText('Notificaciones activadas.')).toBeInTheDocument()
    expect(pushManager.subscribe).toHaveBeenCalledWith(
      expect.objectContaining({ userVisibleOnly: true }),
    )
    const subscribeCall = fetchMock.mock.calls.find(
      ([input]) => String(input) === '/api/notifications/subscriptions',
    )
    expect(JSON.parse(String((subscribeCall?.[1] as RequestInit | undefined)?.body))).toEqual({
      endpoint: 'https://push.example.test/sub/1',
      keys: { p256dh: 'p256dh-key', auth: 'auth-key' },
    })

    fireEvent.click(screen.getByRole('button', { name: 'Enviar prueba' }))
    expect(await screen.findByText('Notificación de prueba enviada.')).toBeInTheDocument()

    pushManager.getSubscription.mockResolvedValue(subscription)
    fireEvent.click(screen.getByRole('button', { name: 'Desactivar' }))
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Activar notificaciones' })).toBeInTheDocument(),
    )
    expect(subscription.unsubscribe).toHaveBeenCalled()
    const unsubscribeCall = fetchMock.mock.calls.find(
      ([input]) => String(input) === '/api/notifications/unsubscribe',
    )
    expect(JSON.parse(String((unsubscribeCall?.[1] as RequestInit | undefined)?.body))).toEqual({
      endpoint: 'https://push.example.test/sub/1',
    })
  })
})
