import { useEffect, useState } from 'react'
import { api, errorMessage, type PushConfig, type PushSubscriptionPayload } from '../api/client'
import { urlBase64ToUint8Array } from '../lib/push'
import { useToast } from './Toast'

type Environment = 'loading' | 'unsupported' | 'no-sw' | 'ready'

async function getReadyRegistration(): Promise<ServiceWorkerRegistration | null> {
  if (!('serviceWorker' in navigator)) return null
  if (typeof navigator.serviceWorker.getRegistration === 'function') {
    const existing = await navigator.serviceWorker.getRegistration()
    if (existing) return existing
  }
  return Promise.race([
    navigator.serviceWorker.ready,
    new Promise<null>((resolve) => {
      window.setTimeout(() => resolve(null), 5000)
    }),
  ])
}

function toPayload(subscription: PushSubscription): PushSubscriptionPayload | null {
  const json = subscription.toJSON() as {
    endpoint?: string
    keys?: { p256dh?: string; auth?: string }
  }
  if (!json.endpoint || !json.keys?.p256dh || !json.keys?.auth) {
    return null
  }
  return {
    endpoint: json.endpoint,
    keys: { p256dh: json.keys.p256dh, auth: json.keys.auth },
  }
}

export function PushNotificationsCard() {
  const { showToast } = useToast()
  const [environment, setEnvironment] = useState<Environment>('loading')
  const [config, setConfig] = useState<PushConfig | null>(null)
  const [subscribed, setSubscribed] = useState(false)
  const [permission, setPermission] = useState<NotificationPermission>('default')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    let active = true
    async function initialize() {
      try {
        const loadedConfig = await api.getPushConfig()
        if (!active) return
        setConfig(loadedConfig)

        if (
          !('serviceWorker' in navigator) ||
          !('PushManager' in window) ||
          !('Notification' in window)
        ) {
          if (active) setEnvironment('unsupported')
          return
        }

        const registration = await getReadyRegistration()
        if (!active) return
        if (!registration) {
          setEnvironment('no-sw')
          return
        }

        const subscription = await registration.pushManager.getSubscription()
        if (!active) return
        setSubscribed(Boolean(subscription))
        setPermission(Notification.permission)
        setEnvironment('ready')
      } catch (err) {
        if (!active) return
        setEnvironment('unsupported')
        setError(errorMessage(err))
      }
    }

    void initialize()
    return () => {
      active = false
    }
  }, [])

  async function activate() {
    if (!config?.enabled || !config.publicKey) return
    setBusy(true)
    setError(null)
    try {
      const requested = await Notification.requestPermission()
      setPermission(requested)
      if (requested !== 'granted') {
        setError('No se otorgó el permiso para mostrar notificaciones.')
        return
      }

      const registration = await getReadyRegistration()
      if (!registration) {
        setError('No hay un service worker activo. Recargá la app e intentá de nuevo.')
        return
      }

      const existing = await registration.pushManager.getSubscription()
      const subscription =
        existing ??
        (await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: urlBase64ToUint8Array(config.publicKey),
        }))
      const payload = toPayload(subscription)
      if (!payload) {
        setError('El navegador devolvió una suscripción push incompleta.')
        return
      }

      await api.subscribePush(payload)
      setSubscribed(true)
      showToast('Notificaciones activadas.')
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  async function deactivate() {
    setBusy(true)
    setError(null)
    try {
      const registration = await getReadyRegistration()
      const subscription = await registration?.pushManager.getSubscription()
      const endpoint = subscription?.endpoint
      if (subscription) {
        await subscription.unsubscribe()
      }
      setSubscribed(false)
      if (endpoint) {
        try {
          await api.unsubscribePush(endpoint)
        } catch (err) {
          setError(errorMessage(err))
        }
      }
      showToast('Notificaciones desactivadas.', 'info')
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  async function sendTest() {
    setBusy(true)
    setError(null)
    try {
      const result = await api.sendTestPush()
      if (result.sent > 0) {
        showToast('Notificación de prueba enviada.')
      } else if (result.expired > 0) {
        setSubscribed(false)
        setError('La suscripción venció. Activá las notificaciones de nuevo.')
      } else {
        setError('No se pudo enviar la notificación de prueba.')
      }
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  const configured = Boolean(config?.enabled && config.publicKey)
  const hourLabel = `${String(config?.hour ?? 9).padStart(2, '0')}:00`

  return (
    <div className="card">
      <div className="section-head">
        <div>
          <h3>Notificaciones</h3>
          <p className="muted">Avisos push un día antes del pago de tarjetas y deudas.</p>
        </div>
        <span className={`badge${subscribed ? ' active' : ''}`}>
          {subscribed ? 'Activadas' : 'Desactivadas'}
        </span>
      </div>

      {environment === 'loading' ? (
        <p className="muted">Cargando notificaciones…</p>
      ) : config && !configured ? (
        <p className="hint">Las notificaciones no están configuradas en el servidor.</p>
      ) : environment === 'unsupported' ? (
        <p className="hint">
          Este navegador no soporta notificaciones push. Usá Chrome en Android o la PWA instalada en
          iPhone.
        </p>
      ) : environment === 'no-sw' ? (
        <p className="hint">
          Las notificaciones se activan desde la app instalada o en la versión publicada. Recargá la
          app e intentá de nuevo.
        </p>
      ) : (
        <>
          {permission === 'denied' ? (
            <p className="hint">
              El navegador bloqueó las notificaciones. Habilitalas desde la configuración del sitio.
            </p>
          ) : (
            <p className="hint">
              Se envían un día antes a las {hourLabel}. En iPhone, primero agregá la app a inicio y
              abrila desde ahí.
            </p>
          )}
          <div className="actions">
            {!subscribed ? (
              <button
                type="button"
                onClick={() => void activate()}
                disabled={busy || permission === 'denied'}
              >
                {busy ? 'Activando…' : 'Activar notificaciones'}
              </button>
            ) : (
              <>
                <button type="button" onClick={() => void sendTest()} disabled={busy}>
                  Enviar prueba
                </button>
                <button
                  type="button"
                  className="secondary"
                  onClick={() => void deactivate()}
                  disabled={busy}
                >
                  Desactivar
                </button>
              </>
            )}
          </div>
        </>
      )}

      {error && (
        <p className="field-error" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
