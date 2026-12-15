# Control Finanzas Fer — Especificación

Aplicación personal de finanzas para llevar el registro de gastos, ingresos, pagos, presupuesto y tarjetas de crédito de forma simple. Un solo dueño, moneda USD (El Salvador), interfaz en español.

## 1. Principios

1. **Un solo libro de movimientos.** Los saldos de cuentas, la deuda de las tarjetas y lo gastado del presupuesto se calculan desde los movimientos más el saldo inicial. No se guardan saldos duplicados que después haya que sincronizar.
2. **Una sola forma de registrar cada cosa.** Gasto, ingreso, transferencia y ajuste son los únicos tipos de movimiento.
3. **La modificación a mano existe, pero deja rastro.** Para corregir un saldo real se crea un movimiento de tipo Ajuste por la diferencia; nunca se pisa un saldo calculado sin registro.
4. **Separar lo que pasó de lo que se planea.** Movimientos = hechos; Presupuesto = límite mensual por categoría; Calendario = próximos pagos (por ahora informativo).
5. **Categorías cerradas.** Se eligen de un catálogo, no se escribe texto libre, para que presupuesto y gasto crucen bien.
6. **Simple primero.** Todo lo que no esté en la Fase 1 queda explícitamente fuera.

## 2. Stack y proyecto

- Proyecto independiente llamado `control-finanzas-fer`, en carpeta propia (`/config/workspace/control-finanzas-fer`). No extiende ni comparte base con `finanzas-personales-sv`.
- Backend: ASP.NET Core (.NET 10) Minimal API + Entity Framework Core + SQLite.
- Frontend: React 19 + TypeScript + Vite, servido por el backend en producción (misma origen).
- Autenticación: un solo dueño con email + contraseña (hash BCrypt) y cookie de sesión httpOnly.
- Dinero en `decimal(12,2)`; fechas de negocio `DateOnly`; zona horaria `America/El_Salvador`. No hay multi-moneda.

## 3. Alcance

### Fase 1 (esta entrega)

- Login de dueño único, logout y sesión por cookie.
- Cuentas: efectivo, banco, tarjeta de crédito y una cuenta de ahorro única. Saldo inicial.
- Categorías de gasto e ingreso (catálogo editable).
- Movimientos: gasto, ingreso, transferencia (incluye pago de tarjeta) y ajuste manual. Crear, editar y eliminar con confirmación.
- Tarjetas: límite, día de corte, día de pago, deuda y crédito disponible calculados, próximo corte/próximo pago, consumos y pago de tarjeta.
- Presupuesto mensual por categoría contra gasto real, con copia del mes anterior.
- Ahorro simple: una cuenta "Ahorro" con entradas y salidas (transferencias desde/hacia cuentas de efectivo o banco).
- Pantalla de Calendario: puerto del `Calendario de pagos.html` actual (misma lógica de eventos, próximos pagos y totales), con las tarjetas leídas de las cuentas.
- Pantalla de Configuración: cuentas, tarjetas, categorías y ajuste de saldo.
- Datos iniciales: categorías por defecto, cuenta "Ahorro" y las 7 tarjetas del calendario actual con sus días de corte/pago.
- Respaldo de SQLite documentado y script.
- Pruebas automáticas de backend y frontend.

### Fase 2 (implementada — ver [`SPEC-FASE2.md`](SPEC-FASE2.md))

- Calendario conectado a reglas recurrentes en la base (`recurring_rules`) y acción "registrar pago" que cree el movimiento.
- Reportes (gasto por categoría, evolución, tarjetas).
- Metas de ahorro.
- Diferido: presupuesto por plantilla automático, presupuesto anual y recordatorios.

### Fuera de alcance (no hacer)

Motor de payoff/avalancha/bola de nieve, puentes de rotación de tarjetas, fondeo/quincenas, checklist, deudas con amortización, multi-moneda, integración bancaria, multi-usuario, PWA offline, sincronización con la app anterior.

## 4. Modelo de datos

### 4.1 `accounts`

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| Name | string(80) | Único (case-insensitive) entre cuentas no archivadas |
| Type | `cash` \| `bank` \| `card` \| `savings` | No cambia después de crear |
| OpeningBalance | decimal(12,2) | **Con signo**: efectivo/banco/ahorro positivo; tarjeta negativa si debe. Se guarda al crear; no se edita después |
| CreditLimit | decimal(12,2)? | Solo tarjeta; opcional, > 0 si viene |
| CutoffDay | int? | Solo tarjeta; 1–31 |
| DueDay | int? | Solo tarjeta; 1–31 |
| IsArchived | bool | Archivada no se ofrece para movimientos nuevos; se conserva su historial |
| CreatedAtUtc | DateTimeOffset | |

Notas:
- Solo existe una cuenta de tipo `savings`, creada por el seed con nombre "Ahorro". El alta de cuentas por API solo permite `cash`, `bank` y `card`.
- El saldo actual no se guarda: `balance = OpeningBalance + suma de efectos de movimientos`.

### 4.2 `categories`

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| Name | string(80) | Único por `Kind` (case-insensitive) |
| Kind | `expense` \| `income` | No cambia después de crear |
| IsArchived | bool | |
| CreatedAtUtc | DateTimeOffset | |

### 4.3 `transactions`

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| Type | `expense` \| `income` \| `transfer` \| `adjustment` | No cambia al editar |
| Date | DateOnly | Fecha del movimiento (define el mes del presupuesto) |
| Amount | decimal(12,2) | Siempre positivo |
| FromAccountId | Guid? | Cuenta de la que sale el dinero (gasto, transferencia, ajuste negativo) |
| ToAccountId | Guid? | Cuenta que recibe (ingreso, transferencia, ajuste positivo) |
| CategoryId | Guid? | Obligatoria en gasto; opcional en ingreso; nula en transferencia y ajuste |
| Note | string(500)? | Opcional |
| CreatedAtUtc / UpdatedAtUtc | DateTimeOffset | |

### 4.4 `budgets`

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| PeriodMonth | DateOnly | Primer día del mes |
| CategoryId | Guid | FK a categoría de tipo gasto |
| Amount | decimal(12,2) | > 0 |
| CreatedAtUtc / UpdatedAtUtc | DateTimeOffset | |

Único por (`PeriodMonth`, `CategoryId`).

## 5. Reglas de negocio

### 5.1 Efecto de cada movimiento sobre los saldos

Todos los movimientos usan el saldo con signo: efectivo/banco/ahorro positivo cuando hay dinero; tarjeta negativa cuando hay deuda.

| Tipo | Requisitos | Efecto |
|---|---|---|
| `expense` | `fromAccountId` activo; `categoryId` de tipo gasto; monto > 0 | `from` −= monto. En tarjeta, la deuda sube. Cuenta en presupuesto por fecha y categoría |
| `income` | `toAccountId` activo; `categoryId` opcional de tipo ingreso; monto > 0 | `to` += monto. En tarjeta, baja la deuda / genera saldo a favor. No cuenta en presupuesto de gastos |
| `transfer` | `from` y `to` activos y distintos; sin categoría; monto > 0 | `from` −= monto, `to` += monto. No es gasto ni ingreso: no afecta presupuesto. Incluye pago de tarjeta (`bank/cash/savings → card`) y entradas/salidas de ahorro |
| `adjustment` | una sola cuenta (`from` o `to`), sin categoría; monto > 0; fecha y nota opcional | Ajusta el saldo real de la cuenta a un objetivo. Se calcula diferencia = objetivo − saldo actual; si es 0 no se crea; si es negativa se guarda con `fromAccountId = cuenta`; si es positiva con `toAccountId = cuenta` |

Reglas adicionales:
- No se bloquean saldos negativos ni se rechaza por superar el límite de la tarjeta: la app registra la realidad. El límite y el disponible son informativos.
- Las cuentas archivadas no se pueden usar en movimientos nuevos, pero sus movimientos históricos se conservan y siguen calculando.
- No se puede archivar la cuenta de ahorro.
- **Editar**: se puede cambiar fecha, monto, cuentas (según el tipo), categoría y nota; el tipo no se cambia. Se revalidan todas las reglas. **Eliminar**: borra el movimiento y recalcula todo; la UI pide confirmación.
- Fechas futuras están permitidas (la app no agenda nada en Fase 1; solo registra).

### 5.2 Ajuste manual de saldo/deuda

- En efectivo/banco/ahorro el usuario ingresa el **saldo real**; en tarjeta ingresa la **deuda real** (número positivo).
- El backend convierte: objetivo con signo = real para efectivo/banco/ahorro; −deuda_real para tarjeta.
- Diferencia = objetivo − saldo_actual. Se registra un movimiento `adjustment` por `|diferencia|` con fecha (hoy por defecto) y nota (por defecto "Ajuste manual"). El saldo resultante queda igual al objetivo.
- Si la diferencia es 0: error `NO_ADJUSTMENT_NEEDED` ("El saldo ya coincide con ese monto.").
- El ajuste aparece en Movimientos y en el detalle de la cuenta/tarjeta, y se puede editar o eliminar como cualquier movimiento.

### 5.3 Tarjetas de crédito

- Deuda actual = si `balance < 0`, `-balance`; si `balance >= 0`, 0. Saldo a favor = `balance` si es positivo.
- Crédito disponible = `CreditLimit + balance` si hay límite; si no hay límite, `null`. Puede quedar negativo si se excede el límite.
- Próximo corte / próximo pago: próxima fecha con el día configurado (ajustado al último día del mes, p. ej. 31 → 30/28) desde hoy; si el día es hoy, cuenta hoy.
- Pagar tarjeta = transferencia desde efectivo/banco/ahorro hacia la tarjeta.
- Ingreso a tarjeta (devolución u otro abono) = movimiento `income` con `toAccountId = tarjeta`; baja la deuda. No modifica el gasto del presupuesto; si se quiere descontar del gasto de una categoría, se edita el gasto original.
- Las tarjetas se crean/editan en Configuración (nombre, límite, día de corte, día de pago). Se pueden archivar si no se usan.

### 5.4 Presupuesto

- Un presupuesto es un monto mensual por categoría de gasto. `PUT` crea o actualiza (upsert) para mes + categoría.
- **Gastado** = suma de movimientos `expense` con fecha dentro del mes y esa categoría, sin importar la cuenta (incluye compras con tarjeta). No cuentan ingresos, transferencias ni ajustes.
- `remaining = amount - spent`.
- Copiar del mes anterior: copia los presupuestos del mes anterior cuyo categoría todavía no tenga presupuesto en el mes destino; no pisa los existentes. Devuelve cuántos copió.
- Se puede eliminar un presupuesto (los gastos no se tocan).
- Aviso visual en la UI al 80 % (cerca) y 100 % (excedido).

### 5.5 Ahorro

- Cuenta única de tipo `savings` llamada "Ahorro", creada por el seed. Su saldo es el calculado con las reglas generales.
- **Entrada**: transferencia desde una cuenta de tipo `cash` o `bank` (activa) hacia Ahorro. **Salida**: transferencia desde Ahorro hacia una cuenta `cash` o `bank` (activa).
- La pantalla Ahorro muestra el saldo y la lista de movimientos que involucran la cuenta (entradas, salidas y ajustes), con botones "Entrada" y "Salida".
- Las entradas/salidas no son gasto ni ingreso: no afectan el presupuesto ni los totales de gasto/ingreso del mes.
- Se puede ajustar el saldo de Ahorro con el ajuste manual general.

### 5.6 Calendario (Fase 1)

- Se conserva la lógica y los datos del `Calendario de pagos.html` actual:
  - Gastos fijos: Gasolina 100 (días 9, 20, 25), Comida 50 (martes y jueves), Aporte Madre 200 (15 y 30), Mantenimiento Vehículo 50 (15), Ahorro Empresarial 50 (30), Internet 33 (24), Luz 35 (5), Internet móvil 13 (13), Gimnasio 30 (8), Spotify 4 (14), opencode 10 (25).
  - Cuotas de deuda: Banco Agrícola 240 (30), BAC Préstamo 171 (3), BAC Extra 153,30 (3), Cuscatlán Extra 1 57,67 (19), Cuscatlán Extra 2 25,90 (19).
  - Tarjetas: se leen de las cuentas activas de tipo tarjeta (día de corte y día de pago). Seed inicial: EMMA Credicomer (20/16), BAC (3/25), UNO (19/13), Niu (22/16), Agrícola Gold (9/3), Agrícola Platinum (9/3), One (11/6).
- Reglas de repetición: reparto en partes iguales entre los días indicados; Comida entre todos los martes y jueves del mes; día 30/31 se ajusta al último día del mes; los eventos se ordenan por día (deuda, pago tarjeta, gasto fijo, corte).
- KPIs calculados desde los datos (no hardcodeados): próximo pago con su monto, total a pagar en 7 días, compromiso mensual (fijos + deudas). Con los datos actuales: fijos 575,00 + deudas 647,87 = 1.222,87 US$.
- Rango de meses: 13 meses desde el mes actual. Filtros de leyenda, búsqueda y rango de "Próximos" se conservan. No crea movimientos (eso es Fase 2).
- El archivo original `Calendario de pagos.html` no se modifica.

## 6. Datos iniciales (seed)

Se ejecuta una sola vez al crear la base (si ya hay cuentas o categorías no hace nada; configurable con `Seed:Defaults=false` para pruebas). La cuenta "Ahorro" se asegura siempre, aunque el seed de categorías/tarjetas esté desactivado:

- Categorías de gasto: Alimentación, Transporte, Servicios, Hogar, Salud, Ocio, Deudas, Ahorro, Otros.
- Categorías de ingreso: Salario, Negocio, Otros ingresos.
- Cuenta de ahorro "Ahorro" (saldo inicial 0).
- Las 7 tarjetas del calendario con sus días de corte/pago, sin límite y con deuda inicial 0.
- No se crean cuentas de efectivo/banco ni movimientos de ejemplo.

## 7. API

Base `/api`. JSON camelCase. Fechas `yyyy-MM-dd`; meses `yyyy-MM`. Errores con cuerpo `{ "code": "CODIGO", "message": "Texto en español" }`. Todas las rutas salvo `/health`, `/health/ready`, `/api/auth/login` y el login estático requieren sesión (401 si no).

### Autenticación

- `POST /api/auth/login` `{ email, password }` → `200 { email }`; cookie httpOnly `cf_session`; credenciales inválidas `401 INVALID_CREDENTIALS`; rate limit 5 intentos/minuto por IP (429).
- `POST /api/auth/logout` → `204`.
- `GET /api/auth/me` → `200 { email }` o `401`.
- Credenciales por configuración/entorno: `Auth:Email`, `Auth:PasswordHash` (BCrypt); `--hash-password` imprime un hash.

### Cuentas y categorías

- `GET /api/accounts?includeArchived=false` → `AccountDto[]` con `balance`, `debt`, `availableCredit`, `nextCutoffDate`, `nextDueDate`.
- `POST /api/accounts` `{ name, type, initialAmount?, creditLimit?, cutoffDay?, dueDay? }` (`type`: cash/bank/card; `initialAmount` = saldo inicial o deuda inicial según tipo).
- `PUT /api/accounts/{id}` `{ name, creditLimit?, cutoffDay?, dueDay? }` (no cambia tipo ni saldo inicial).
- `POST /api/accounts/{id}/archive`, `POST /api/accounts/{id}/restore`.
- `POST /api/accounts/{id}/adjust` `{ actualBalance, date?, note? }` → devuelve el movimiento creado y la cuenta actualizada. `actualBalance` es saldo real o deuda real si es tarjeta.
- `GET /api/categories?includeArchived=false` → `{ id, name, kind, isArchived }[]`.
- `POST /api/categories` `{ name, kind }`; `PUT /api/categories/{id}` `{ name }`; `POST /api/categories/{id}/archive|restore`.
- `GET /api/summary?month=yyyy-MM` opcional para totales de cuentas y del mes (la UI puede calcular con las listas; si no se usa, no es obligatorio).

### Movimientos

- `GET /api/transactions?from=yyyy-MM-dd&to=yyyy-MM-dd&accountId=&categoryId=&type=` → `{ items: TransactionDto[], totalExpenses, totalIncome }`; ordenados por fecha descendente y creación descendente. `totalExpenses`/`totalIncome` excluyen transferencias y ajustes y respetan los filtros de cuenta/categoría/fecha (no el filtro de tipo si se pide un tipo puntual: se calculan sobre lo listado).
- `POST /api/transactions` `{ type, amount, date, fromAccountId?, toAccountId?, categoryId?, note? }`.
- `PUT /api/transactions/{id}` mismo cuerpo; el `type` debe ser el mismo del movimiento.
- `DELETE /api/transactions/{id}` → `204`.
- `TransactionDto`: id, type, amount, date, fromAccountId, fromAccountName, toAccountId, toAccountName, categoryId, categoryName, note, createdAt.

### Presupuesto

- `GET /api/budgets?month=yyyy-MM` → `{ month, items: [{ id, categoryId, categoryName, amount, spent, remaining }], totalBudgeted, totalSpent, totalRemaining }`.
- `PUT /api/budgets` `{ month, categoryId, amount }` → crea/actualiza y devuelve el ítem con spent/remaining.
- `DELETE /api/budgets/{id}` → `204`.
- `POST /api/budgets/copy-previous` `{ month }` → `{ copied: n }`.

### Ahorro

- `GET /api/savings` → `{ account: AccountDto, balance, movements: TransactionDto[] }`.
- `POST /api/savings/entries` `{ amount, date, fromAccountId, note? }` → transferencia cuenta → Ahorro.
- `POST /api/savings/withdrawals` `{ amount, date, toAccountId, note? }` → transferencia Ahorro → cuenta.

### Salud

- `GET /health` → `{ status: "ok" }`.
- `GET /health/ready` → verifica SQLite.

## 8. Interfaz

- Rutas: `/login`, `/movimientos` (inicio), `/presupuesto`, `/tarjetas`, `/ahorro`, `/calendario`, `/configuracion`.
- Navegación visible con las 6 secciones + botón de tema día/noche + salir. Responsive (móvil ~390 px sin scroll horizontal).
- Estética basada en el calendario actual: fondo oscuro violáceo, tarjetas redondeadas, acentos rosa/menta/celeste, tipografía Inter/Inter Tight con fallback del sistema; tema claro disponible. Sin librería de UI pesada.
- Formato de dinero: `1.234,56 US$` (como el calendario). Fechas visibles cortas en español (ej. "15 dic").
- Errores siempre en español, nunca JSON crudo; estados vacíos y de carga claros.
- **Movimientos**: formulario de registro arriba (Gasto / Ingreso / Transferencia; monto; categoría; cuenta(s); fecha por defecto hoy; nota opcional) + lista del mes con filtros (mes anterior/siguiente, cuenta, categoría, tipo) + totales de gastos e ingresos del mes. Editar/eliminar con confirmación.
- **Presupuesto**: selector de mes; totales; lista por categoría con barra y aviso 80/100 %; agregar/editar/eliminar presupuesto; "Copiar del mes anterior".
- **Tarjetas**: listado con deuda, límite, disponible, próximo corte y pago; detalle con movimientos; acciones "Registrar gasto", "Pagar tarjeta" y "Ajustar saldo". Crear/editar tarjetas desde Configuración (y acceso desde estado vacío).
- **Ahorro**: saldo grande, botones "Entrada" y "Salida" (con cuenta contraparte, fecha, nota), lista de movimientos.
- **Calendario**: réplica funcional del HTML (grilla mensual, detalle del día, próximos con búsqueda/rango, leyenda ocultable, totales y KPIs).
- **Configuración**: cuentas (crear/editar/archivar/restaurar, ajustar saldo), tarjetas, categorías (crear/renombrar/archivar/restaurar).

## 9. Operación

- Base SQLite en `ConnectionStrings__Default` o por defecto `Data Source=data/control-finanzas.db` (relativo al contenido de la app; configurable). Migraciones EF aplicadas al iniciar; seed inicial idempotente.
- `scripts/start-dev.sh`: levanta API (puerto 5032) y Vite (puerto 5174) con credenciales de desarrollo (`owner@example.test` / `test1234`, solo dev).
- `scripts/backup-sqlite.sh`: respaldo con `sqlite3 .backup` (o `VACUUM INTO`) a una carpeta configurable, con retención.
- `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test`, `npm run build`.

## 10. Criterios de aceptación de Fase 1

1. Se puede iniciar sesión, navegar las 6 secciones y cerrar sesión.
2. Se crean cuentas de efectivo/banco/tarjeta y categorías; existen los datos iniciales.
3. Un gasto con tarjeta sube la deuda y cuenta en el presupuesto de su categoría y mes.
4. Pagar la tarjeta (transferencia) baja banco y deuda sin cambiar el presupuesto.
5. Un ingreso a tarjeta baja la deuda; un ingreso a banco sube el saldo.
6. Un ajuste manual deja el saldo/deuda exactamente en el valor real y queda como movimiento visible/editable/eliminable.
7. El presupuesto muestra presupuestado, gastado y restante correctos; copiar del mes anterior no pisa lo existente.
8. Ahorro recibe entradas y salidas, muestra su saldo y no afecta presupuesto ni totales de gasto/ingreso.
9. El calendario muestra los eventos del HTML original con los totales correctos (1.222,87 US$ de compromiso mensual) y las tarjetas configuradas.
10. Tests de backend y frontend en verde y build de producción del frontend correcto.
