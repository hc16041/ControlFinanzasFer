# Notificaciones push — Control Finanzas Fer

- Objective: agregar notificaciones push web para avisar un día antes del vencimiento de pago de tarjetas y de deudas/préstamos, con activación desde Configuración y envío programado desde el backend.
- Branch: `main` | Delivery strategy: `ask-on-risk` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test`, `npm run build`
- Runtime: ASP.NET Core .NET 10 + EF Core/SQLite; frontend React 19 + Vite PWA; push web con VAPID.

## Specs

- S1: Notificaciones push web activables y desactivables por dispositivo desde Configuración, con permiso del navegador, suscripción de la PWA, estado visible y envío de prueba. En iPhone requiere la PWA instalada; el aviso se muestra cuando el navegador lo permite.
- S2: Tarjetas: enviar recordatorio "un día antes" de la fecha máxima de pago (`dueDay`) de cada tarjeta activa con deuda mayor que cero. No notificar tarjetas archivadas, sin día de pago o sin deuda.
- S3: Deudas/préstamos: enviar recordatorio "un día antes" del día de pago de cada deuda activa no-tarjeta con saldo mayor que cero y pago mensual configurado; también contemplar cuotas de deuda del calendario (`RecurringRuleKind.Debt`) sin vínculo a una deuda o con nombre no duplicado. Las deudas tipo tarjeta no se notifican por separado para evitar duplicados con S2.
- S4: El backend evalúa los recordatorios todos los días a la hora local configurada (default 09:00 en `America/El_Salvador`, configurable con `Notifications__Hour`), agrupa los vencimientos por suscripción en un solo push, no reenvía el mismo recordatorio al mismo dispositivo, reintenta fallas transitorias y elimina suscripciones vencidas (HTTP 404/410). Las rutas `/api` y `/health` siguen sin cachearse y no se guardan datos financieros en el service worker.
- S5: Persistencia EF Core con migración para suscripciones push y entregas; API autenticada `/api/notifications/config`, `/api/notifications/subscriptions`, `/api/notifications/unsubscribe` y `/api/notifications/test`; claves VAPID y subject configurables por variables de entorno; service worker con eventos `push` y `notificationclick`; sin romper configuración existente.
- S6: Calidad y entrega: tests backend (recordatorios, deduplicación, endpoints, configuración) y frontend (UI de notificaciones), build PWA, lint, documentación y despliegue en producción con verificación de salud, service worker y configuración.

## Tasks

- T1 | S5 | inline | done | Entidades `PushSubscription`/`NotificationDelivery`, DbContext, migración `AddPushNotifications`, `NotificationOptions` VAPID y comando `--generate-vapid-keys`.
- T2 | S2, S3, S4 | inline | done | `DueDateCalculator`, `NotificationService`, `WebPushSender`, `PushNotificationBackgroundService`, deduplicación y `NotificationTests` (33 tests backend).
- T3 | S1, S5 | inline | done | `NotificationEndpoints`, `PushNotificationsCard`, cliente API, `push-sw.js`, `vite-plugin-pwa` importScripts y tests frontend (22 tests).
- T4 | S6 | inline | done | README/env/compose, verificación local con Web Push real y despliegue en producción healthy.

## Log

### L1 — Pedido (verbatim)

Demole con este paso de las notificaciones push, me interesan, por cierto para el tema de fecha maxima de pago para las tarjetas, para las deudas como pago de pago prestamos, esas si quisiera que tuvieramos notificacion de un dia antes.

### L2 — Decisiones de implementación

- Recordatorios de tarjetas: cuentas activas tipo tarjeta con deuda > 0 y `dueDay`; se evalúa `DueDateCalculator.NextOccurrence` contra mañana (con clamp de fin de mes). No se notifican tarjetas sin deuda ni archivadas.
- Recordatorios de deudas: deudas activas no-tarjeta con saldo > 0. Si tienen una regla de calendario vinculada se usa el calendario de esa regla; si no, se usa `dueDay` cuando `monthlyPayment > 0`. También se incluyen reglas de deuda sin vínculo (`DebtId` nulo) cuyo nombre no coincida con una deuda activa. Las deudas tipo tarjeta se omiten para no duplicar el aviso de la tarjeta.
- Envío: un push resumido por suscripción con tarjetas y deudas; deduplicación por `(suscripción, reminderKey)`; log de entregas exitosas; reintento de fallas transitorias en la siguiente pasada; eliminación de suscripciones con HTTP 404/410.
- Horario: hora local de `Finance__TimeZone` (default `America/El_Salvador`), desde `Notifications__Hour` (default 9). El background service revisa cada 15 minutos desde esa hora.
- Configuración: VAPID por variables de entorno (`Notifications__VapidPublicKey`, `Notifications__VapidPrivateKey`, `Notifications__Subject`); comando `--generate-vapid-keys`; activación manual desde **Configuración → Notificaciones** con botón de prueba.
- Service worker: `push-sw.js` importado por Workbox; muestra la notificación y al hacer clic enfoca o abre `/tarjetas`, `/deudas` o `/calendario` según el payload. Las APIs siguen siendo `NetworkOnly`.

### L3 — Verificación y despliegue (2026-12-18)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 33/33 tests en verde (incluye configuración, suscripciones/upsert/validación/test, recordatorios de tarjetas/deudas/reglas sin vínculo, deduplicación, suscripción expirada y clamp de fin de mes).
- Frontend: `npm test` → 9 archivos / 22 tests en verde; `npm run lint` sin errores (solo warnings preexistentes); `npm run build` OK con `vite-plugin-pwa` y `push-sw.js` importado por `sw.js`.
- Prueba real local: PWA + service worker + VAPID + Web Push real en Chromium persistente; suscripción desde Configuración, envío de prueba y notificación visible con título/cuerpo/tag/datos correctos.
- Producción: imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` healthy en `infra_proxy-net`; respaldo previo de datos en `/home/ubuntu/apps/control-finanzas-fer/data-backup-20261218T173358Z`; `.env` del host (600) actualizado con claves VAPID, subject `mailto:` del dueño y hora 9; migración `AddPushNotifications` aplicada al iniciar.
- Verificación pública: `/health` OK; `/sw.js` 200 con `importScripts("push-sw.js")`; `/push-sw.js` 200; `/manifest.webmanifest` 200; `/api/notifications/config` responde 401 sin sesión (ruta protegida activa); service worker activo en producción sin errores de página.
- Pendiente del usuario: abrir la PWA en el teléfono, entrar a **Configuración → Notificaciones**, pulsar **Activar notificaciones** y **Enviar prueba**; confirmar permiso del sistema. Los avisos reales de vencimiento se enviarán desde las 09:00 (hora de El Salvador) del día anterior.
