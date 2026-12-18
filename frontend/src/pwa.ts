import { registerSW } from 'virtual:pwa-register'

function removeBanner(): void {
  document.getElementById('cf-pwa-banner')?.remove()
}

function showBanner(message: string, actionLabel?: string, onAction?: () => void): void {
  removeBanner()
  const banner = document.createElement('div')
  banner.id = 'cf-pwa-banner'
  banner.className = 'pwa-banner'
  banner.setAttribute('role', 'status')

  const text = document.createElement('span')
  text.textContent = message
  banner.append(text)

  if (actionLabel && onAction) {
    const action = document.createElement('button')
    action.type = 'button'
    action.className = 'secondary small'
    action.textContent = actionLabel
    action.addEventListener('click', onAction)
    banner.append(action)
  }

  const close = document.createElement('button')
  close.type = 'button'
  close.className = 'icon-btn pwa-banner-close'
  close.setAttribute('aria-label', 'Cerrar aviso')
  close.textContent = '×'
  close.addEventListener('click', removeBanner)
  banner.append(close)

  document.body.append(banner)
}

export function registerServiceWorker(): void {
  if (typeof window === 'undefined' || !('serviceWorker' in navigator)) return

  const updateSW = registerSW({
    onNeedRefresh() {
      showBanner('Hay una versión nueva disponible.', 'Actualizar', () => {
        void updateSW(true)
      })
    },
    onOfflineReady() {
      showBanner('La app quedó lista para abrir sin conexión.')
    },
  })
}
