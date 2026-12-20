# Control Finanzas Fer

Aplicación personal, simple y de un solo dueño para registrar gastos, ingresos, pagos, transferencias, presupuesto, tarjetas de crédito y ahorro. Moneda USD, interfaz en español.

Es un proyecto independiente de `finanzas-personales-sv`: no comparte base, código ni despliegue con la app anterior.

La especificación completa está en [`docs/SPEC.md`](docs/SPEC.md) y la Fase 2 en [`docs/SPEC-FASE2.md`](docs/SPEC-FASE2.md). El avance está en [`odd/tasks/fase1-control-finanzas.md`](odd/tasks/fase1-control-finanzas.md) y [`odd/tasks/fase2-control-finanzas.md`](odd/tasks/fase2-control-finanzas.md).

## Qué incluye la Fase 1

- Login de dueño único (cookie httpOnly) y logout.
- **Movimientos**: gasto, ingreso, transferencia (incluye pago de tarjeta) y ajuste; crear, editar y eliminar. Filtros por mes, cuenta, categoría y tipo. Totales de gastos e ingresos del mes.
- **Saldo derivado**: los saldos de cuentas y la deuda de tarjetas se calculan con los movimientos + saldo inicial. No se editan a mano; para corregir se usa **Ajustar saldo**, que registra un movimiento de ajuste por la diferencia.
- **Presupuesto**: monto mensual por categoría contra gasto real; copiar del mes anterior sin pisar lo existente; avisos al 80 % y 100 %.
- **Tarjetas**: deuda, límite, crédito disponible, próximo corte y pago, consumos, registrar gasto y pagar tarjeta (transferencia).
- **Compras**: optimizador de tarjetas de crédito de El Salvador según categoría, monto, fecha y topes mensuales. Incluye alertas de **Días de Oro** (día 20 y 25), tarjeta recomendada y respaldo, ahorro estimado, registro de compras del mes, progreso de topes (Niu $35, BAC $35, Emma $20), reinicio automático/manual del mes y catálogo de las 7 tarjetas.
- **Ahorro**: cuenta única "Ahorro" con entradas y salidas simples (transferencias desde/hacia efectivo o banco). No afecta el presupuesto.
- **Metas de ahorro**: nombre, monto objetivo y fecha opcional; aportes y retiros con historial, progreso y restante. Es seguimiento de asignación y no mueve el saldo de la cuenta Ahorro.
- **Calendario**: reglas recurrentes editables en base (gastos fijos y cuotas de deudas) + tarjetas desde las cuentas; próximos 13 meses, KPIs y totales calculados; botón **Registrar pago** crea el gasto vinculado y marca la ocurrencia como pagada (no se puede pagar dos veces; si se elimina el movimiento vuelve a quedar pendiente). Seed inicial con los datos actuales del calendario (fijos 575 + deudas 647,87 = 1.222,87 US$).
- **Reportes**: resumen del mes con gasto por categoría vs. mes anterior (exportable a CSV), evolución de ingresos y gastos de 12 meses y resumen de tarjetas (deuda, límite, disponible, gastos y pagos del mes).
- **Configuración**: cuentas, tarjetas, categorías y ajuste de saldo.
- Datos iniciales: categorías por defecto, "Ahorro", las 7 tarjetas del calendario actual y las 16 reglas recurrentes iniciales.
- Tema día/noche, diseño responsive y textos/errores en español.

La Fase 2 está detallada en [`docs/SPEC-FASE2.md`](docs/SPEC-FASE2.md). Queda diferido: presupuesto por plantilla automático, resumen anual y recordatorios. No incluye motor de payoff, puentes, fondeo, multi-moneda ni sincronización bancaria.

## Estructura

```
control-finanzas-fer/
  backend/
    ControlFinanzas.Api/          ASP.NET Core (.NET 10) + EF Core + SQLite
    ControlFinanzas.Api.Tests/    xUnit (servicios vía API + reglas)
  frontend/                       React 19 + TypeScript + Vite
  docs/SPEC.md                    especificación de producto y técnica
  odd/tasks/                      seguimiento de Fase 1
  scripts/                        inicio dev, build producción y respaldo SQLite
  Dockerfile / docker-compose.yml
```

## Desarrollo

Requisitos: .NET SDK 10 (ver `global.json`), Node.js 24 y npm. `sqlite3` solo es necesario para el script de respaldo.

```sh
./scripts/start-dev.sh
```

Levanta la API en `http://localhost:5032` y Vite en `http://localhost:5174` (el frontend hace proxy de `/api` y `/health` a la API). La base SQLite queda en `data/control-finanzas.db` y se migra/siembra al iniciar.

Credenciales de desarrollo (solo dev, definidas en `scripts/start-dev.sh`): `owner@example.test` / `test1234`.

Alternativa manual:

```sh
# API
dotnet run --project backend/ControlFinanzas.Api --urls http://localhost:5032
# En otra terminal: frontend
cd frontend && npm install && npm run dev
```

## Pruebas

```sh
dotnet test backend/ControlFinanzas.sln
cd frontend && npm test
cd frontend && npm run build
cd frontend && npm run lint
```

## Configuración

| Variable | Descripción |
|---|---|
| `Auth__Email` | Correo del dueño |
| `Auth__PasswordHash` | Hash BCrypt de la contraseña |
| `ConnectionStrings__Default` | Cadena SQLite; por defecto `Data Source=<content-root>/data/control-finanzas.db` |
| `Finance__TimeZone` | Zona horaria de fechas de negocio (default `America/El_Salvador`) |
| `Seed__Defaults` | `false` desactiva el seed inicial (categorías y tarjetas); la cuenta de ahorro siempre se asegura |

Generar un hash de contraseña:

```sh
dotnet run --project backend/ControlFinanzas.Api -- --hash-password
```

## Producción

Con Docker (recomendado en el VPS):

```sh
cp env.example .env   # completar AUTH_EMAIL y AUTH_PASSWORD_HASH
docker compose up -d --build
```

El contenedor publica en `127.0.0.1:5032`, sirve el frontend compilado desde el mismo origen y aplica migraciones + seed al iniciar. Detrás de un proxy reverso (Nginx Proxy Manager, etc.) alcanza con apuntar el subdominio a `http://127.0.0.1:5032`; el backend ya procesa `X-Forwarded-For/Proto`.

### Uso como app en el teléfono (PWA)

El frontend es una PWA instalable y requiere HTTPS (el despliegue detrás de Nginx Proxy Manager ya lo cumple). En Chrome/Edge se puede usar **Instalar app**; en Safari iOS, **Compartir → Agregar a inicio**.

- El service worker precachea el shell y los assets estáticos (incluidas las fuentes, ahora self-hosted). Las rutas `/api` y `/health` son siempre `NetworkOnly`: no se cachean datos financieros ni se permiten escrituras offline.
- Al abrir sin conexión se muestra una pantalla **Sin conexión** con reintento automático al volver internet. Si se pierde la conexión con la app abierta, aparece un aviso.
- El backend sirve `index.html`, `manifest.webmanifest`, `sw.js` y `workbox-*.js` con `Cache-Control: no-cache`, y reconoce `.webmanifest` como `application/manifest+json`.
- Cuando un despliegue nuevo genera otro service worker, la app muestra un aviso para actualizar sin perder el trabajo en curso.
- El service worker solo se registra en builds de producción (`npm run build` / Docker); en desarrollo Vite no lo activa.

### Notificaciones push

Los recordatorios push avisan **un día antes** del vencimiento de pago de:

- tarjetas activas con deuda y día de pago configurado;
- deudas/préstamos activos no-tarjeta con saldo y pago mensual configurado (o con una cuota vinculada en el calendario);
- cuotas de deuda del calendario sin vínculo a una deuda registrada y sin nombre duplicado.

Configuración:

1. Generar las claves VAPID:
   ```sh
   dotnet run --project backend/ControlFinanzas.Api -- --generate-vapid-keys
   ```
2. Definir en el entorno del contenedor o `.env`:
   - `NOTIFICATIONS_VAPID_PUBLIC_KEY` / `NOTIFICATIONS_VAPID_PRIVATE_KEY` (las imprime el comando anterior).
   - `NOTIFICATIONS_SUBJECT`: contacto VAPID, por ejemplo `mailto:tu@correo.com`.
   - `NOTIFICATIONS_HOUR`: hora local (0-23) desde la que se revisan los vencimientos; default `9` en `Finance__TimeZone` (`America/El_Salvador`).
3. Abrir **Configuración → Notificaciones → Activar notificaciones** en el teléfono o navegador. En iPhone primero hay que instalar la PWA y abrirla desde el ícono en inicio. El botón **Enviar prueba** permite comprobar la recepción.
4. El backend revisa cada 15 minutos desde la hora configurada, envía un único push resumido por suscripción, no repite el mismo recordatorio en el mismo dispositivo, reintenta fallas transitorias y elimina suscripciones vencidas (HTTP 404/410). No se cachean respuestas de `/api` ni datos financieros en el service worker.

Sin Docker:

```sh
./scripts/build-prod.sh
cd dist-server && Auth__Email=tu@correo.com Auth__PasswordHash='$2a$...' dotnet ControlFinanzas.Api.dll
```

### Respaldo

```sh
./scripts/backup-sqlite.sh
```

Usa `sqlite3 .backup` (respaldo en caliente) y guarda en `backups/` con retención de 30 días (`BACKUP_DIR`, `BACKUP_DB_PATH`, `BACKUP_RETENTION_DAYS` configurables). Ejemplo de cron diario a las 03:00:

```cron
0 3 * * * cd /ruta/a/control-finanzas-fer && BACKUP_DIR=/ruta/backups ./scripts/backup-sqlite.sh >> /var/log/control-finanzas-backup.log 2>&1
```

En Docker, respaldar el volumen `control-finanzas-data` o ejecutar el script dentro del contenedor si tiene `sqlite3`.

## Reglas rápidas

- **Gasto**: baja efectivo/banco/ahorro o sube la deuda de la tarjeta. Cuenta en el presupuesto del mes por la fecha.
- **Ingreso**: sube efectivo/banco/ahorro; en tarjeta reduce la deuda. No cuenta en el presupuesto de gastos.
- **Transferencia**: mueve plata entre cuentas propias; pagar tarjeta es una transferencia hacia la tarjeta. No es gasto ni ingreso.
- **Ajuste**: fija el saldo/deuda real y registra la diferencia como movimiento visible y editable.
- **Ahorro**: transferencias desde/hacia cuentas de efectivo o banco; el saldo es el de la cuenta "Ahorro".
- **Presupuesto**: gastado = suma de gastos del mes y categoría, sin importar la cuenta (incluye tarjeta).
