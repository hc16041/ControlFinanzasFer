self.addEventListener('push', (event) => {
  let payload = {}
  if (event.data) {
    try {
      payload = event.data.json()
    } catch {
      payload = { body: event.data.text() }
    }
  }

  const title =
    payload && typeof payload.title === 'string' && payload.title
      ? payload.title
      : 'Control Finanzas Fer'
  const url =
    payload && typeof payload.url === 'string' && payload.url ? payload.url : '/'

  event.waitUntil(
    self.registration.showNotification(title, {
      body: payload && typeof payload.body === 'string' ? payload.body : '',
      icon: '/pwa-192x192.png',
      badge: '/pwa-64x64.png',
      tag: payload && typeof payload.tag === 'string' && payload.tag ? payload.tag : 'cf-notification',
      data: { url },
    }),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const targetPath =
    event.notification.data && typeof event.notification.data.url === 'string'
      ? event.notification.data.url
      : '/'
  let targetUrl
  try {
    targetUrl = new URL(targetPath, self.location.origin).href
  } catch {
    targetUrl = self.location.origin + '/'
  }

  event.waitUntil(
    (async () => {
      const windowClients = await clients.matchAll({ type: 'window', includeUncontrolled: true })
      for (const client of windowClients) {
        if (client.url === targetUrl && 'focus' in client) {
          return client.focus()
        }
      }

      for (const client of windowClients) {
        let origin = ''
        try {
          origin = new URL(client.url).origin
        } catch {
          continue
        }
        if (origin !== self.location.origin) continue
        if ('focus' in client) await client.focus()
        if ('navigate' in client) {
          try {
            return await client.navigate(targetUrl)
          } catch {
            break
          }
        }
        break
      }

      if (clients.openWindow) {
        return clients.openWindow(targetUrl)
      }
      return undefined
    })(),
  )
})
