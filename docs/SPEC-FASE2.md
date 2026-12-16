# Control Finanzas Fer — Especificación Fase 2

Continúa la Fase 1 (`docs/SPEC.md`) sin romper sus reglas: un solo libro de movimientos, saldos derivados, presupuesto por categoría, tarjetas y ahorro simple.

## 1. Alcance

### 2A. Calendario conectado a la base (reglas recurrentes + registrar pago)

- Tabla `recurring_rules` editable desde la UI; se eliminan los datos hardcodeados del frontend.
- Reglas de días del mes con **montos por día** opcionales: `dayAmounts: [{ day, grossAmount, discount }]`; el total de cada día es `grossAmount − discount`, el detalle del evento muestra `gasto` y `descuento`, y el monto mensual de la regla es la suma de los totales. Si no hay `dayAmounts`, el monto se reparte en partes iguales como antes.
- El calendario se genera en el backend a partir de las reglas activas + las cuentas de tipo tarjeta.
- Botón **Registrar pago** en cada ocurrencia pendiente de una regla: crea un movimiento `expense` vinculado a la regla y la ocurrencia, y deja la ocurrencia marcada como pagada. Si la categoría de la regla es `Ahorro` (p. ej. Ahorro Empresarial), el pago no pide cuenta de origen: crea un movimiento `savings` de entrada a la cuenta Ahorro vinculado a la ocurrencia y lo aplica como aporte a la meta (o reutiliza un ahorro ya registrado en esa fecha sin regla, vinculándolo sin duplicarlo ni tocar la meta).
- Seed inicial: las reglas salen de los datos actuales del calendario (gastos fijos y cuotas de deudas); las tarjetas siguen viniendo de las cuentas.

### 2B. Reportes

- Resumen del mes: gastos, ingresos, neto y gasto por categoría comparado con el mes anterior.
- Evolución mensual de ingresos vs. gastos (últimos 12 meses por defecto).
- Resumen de tarjetas: deuda actual, límite, disponible, gastos del mes y pagos del mes por tarjeta.
- Exportar CSV de la tabla de categorías (desde el frontend).

### 2C. Metas de ahorro

- Metas con nombre, monto objetivo y fecha objetivo opcional.
- Cada **Entrada** o **Salida** de ahorro se registra como movimiento propio de la cuenta Ahorro (sin cuenta de efectivo/banco contraparte) y se aplica automáticamente a la meta activa: aporte al entrar, retiro al salir. Si hay varias metas activas, se elige la meta en el modal.
- Progreso = aportes − retiros (nunca menor que cero); historial con movimientos automáticos.
- No afectan presupuesto, totales de gasto/ingreso ni reportes.
- Crear, editar, archivar/reactivar y ver historial; editar/eliminar un movimiento de ahorro recalcula la meta vinculada.

### 2D. Control de deudas (análisis bola de nieve y pagos adicionales)

- Deudas propias (`normal`, `card`, `extrafinanciamiento`) con tasa anual opcional (`null` = pendiente, se calcula 0%), saldo de capital y fecha de saldo/corte, pago mensual/cuota, día de pago y vínculo opcional a cuenta tarjeta. La **bola de nieve aplica solo a deudas normales y extrafinanciamientos**; las tarjetas (`card`) se controlan aparte con **ruleteo** en la pantalla Tarjetas y no entran en `snowball` ni en la proyección.
- Cálculo legal salvadoreño: interés simple diario sobre capital con base 365/366 y días transcurridos; sin capitalización ni interés sobre comisiones; pago se imputa primero a intereses y luego a capital; extrafinanciamiento separado de las operaciones normales de la tarjeta (Ley del Sistema de Tarjetas de Crédito arts. 17, 18, 22; Ley de Protección al Consumidor art. 12; Ley Contra la Usura art. 13-B).
- Pago adicional (alta/edición/eliminación) con fecha entre la fecha del saldo y hoy; recalcula cronológicamente el saldo, interés acumulado y desglose interés/capital; rechaza pagos que excedan el saldo.
- Vínculo opcional `RecurringRule.DebtId` (solo cuotas `debt` a deudas no tarjeta): al pagar la ocurrencia en el calendario se crea el gasto y, en la misma transacción, un pago de deuda vinculado al movimiento (`MovementId`); borrar/editar el movimiento desde Movimientos sincroniza o revierte el pago de deuda. Los pagos vinculados no se editan/eliminan desde Deudas.
- Ajuste de saldo por deuda (`DebtAdjustment`): fija capital e interés acumulado reales del banco a una fecha (<= hoy, >= fecha del saldo), guarda el antes/después y recalcula los eventos posteriores; se puede eliminar y no hay ajuste si los valores ya coinciden (`NO_ADJUSTMENT_NEEDED`).
- Análisis bola de nieve (sin tarjetas): orden ascendente por saldo total, simulación con pago extra mensual y comparación contra línea base (meses, fecha de liquidación, interés total, pagos liberados que rotan a la siguiente deuda).
- `POST /api/debts/import-cards` importa tarjetas activas con deuda > 0 sin vínculo previo; tasa y pago mensual quedan pendientes. Documento de análisis: `docs/analisis-deudas-bola-nieve.md`.

### 2E. Diferido (no se implementa en esta fase)

Presupuesto por plantilla automático, resumen anual de presupuesto y recordatorios.

## 2. Modelo de datos

### 2.1 `recurring_rules`

| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| Name | string(80) | Obligatorio |
| Kind | `expense` \| `debt` | Gasto fijo o cuota de deuda |
| Amount | decimal(12,2) | > 0; es el total mensual de la regla |
| CategoryId | Guid | Categoría de tipo gasto (para mostrar y para el movimiento al pagar) |
| AccountId | Guid? | Cuenta por defecto sugerida al registrar pago; opcional |
| DaysCsv | string? | Días del mes 1–31 separados por coma; excluyente con `WeekdaysCsv` |
| WeekdaysCsv | string? | Días ISO 1–7 (1=lunes … 7=domingo) separados por coma; excluyente con `DaysCsv` |
| IsArchived | bool | Archivada no genera eventos |
| CreatedAtUtc / UpdatedAtUtc | DateTimeOffset | |

Reglas:
- Debe tener exactamente un tipo de horario: `Days` (1–31, sin duplicados, ordenados) o `Weekdays` (1–7, sin duplicados).
- `CategoryId` debe existir, ser de tipo gasto y estar activa al crear/editar.
- `AccountId` si viene debe existir y estar activa.
- No se elimina: se archiva/restaura.
- Nombre obligatorio (1–80).

### 2.2 Cambios en `transactions`

- `RecurringRuleId` (Guid?, FK a `recurring_rules`, restrict) y `OccurrenceDate` (DateOnly?) opcionales.
- Un movimiento creado desde el calendario guarda la regla y la fecha de ocurrencia que paga. La ocurrencia está pagada si existe un movimiento con esa pareja (`RecurringRuleId`, `OccurrenceDate`).
- Si se elimina el movimiento, la ocurrencia vuelve a quedar pendiente. Editar el movimiento mantiene el vínculo.
- No se permiten dos movimientos con la misma pareja regla+ocurrencia (`ALREADY_PAID`).

### 2.3 `savings_goals` y `savings_goal_movements`

`SavingsGoal`: Id, Name(80), TargetAmount decimal(12,2) > 0, TargetDate DateOnly?, IsArchived, CreatedAtUtc/UpdatedAtUtc.
`SavingsGoalMovement`: Id, GoalId (FK cascade), MovementId (Guid?, movimiento `savings` origen), Type (`contribution` \| `withdrawal`), Amount decimal(12,2) > 0, Date DateOnly, Note(500)?, CreatedAtUtc.

Reglas:
- Nombre único (case-insensitive) entre metas no archivadas.
- `SavedAmount = max(0, suma(contribution) − suma(withdrawal))`; `Remaining = TargetAmount − SavedAmount`; `Progress = SavedAmount / TargetAmount` (número, puede superar 1).
- Retiro manual no puede superar `SavedAmount` (`INSUFFICIENT_GOAL_SAVINGS`). Los retiros automáticos desde Ahorro se limitan a lo ahorrado en la meta.
- Movimientos de ahorro usan el tipo `savings` de un solo lado de la cuenta Ahorro (`ToAccountId` en entrada, `FromAccountId` en salida); no requieren cuenta contraparte ni afectan otras cuentas, presupuesto o reportes.
- Con una sola meta activa, la entrada/salida se vincula automáticamente; con varias activas, `goalId` es obligatorio (`GOAL_REQUIRED`); sin metas activas solo mueve el saldo.
- Editar o eliminar un movimiento `savings` recalcula/revierte su `SavingsGoalMovement` vinculado.
- Migración: los `Transfer` históricos entre una cuenta y Ahorro pasan a `savings` de un solo lado; no se crean aportes históricos nuevos.
- Fecha por defecto hoy; nota opcional.
- Archivar/restaurar; no afecta cuentas, presupuesto ni reportes.

## 3. Reglas del calendario (backend)

- Rango de consulta `from`–`to` (DateOnly); por defecto primer día del mes actual al último día de 13 meses contados desde el mes actual. Máximo 24 meses.
- Para cada mes del rango y cada regla activa:
  - `Weekdays`: cada día del mes cuyo día ISO esté en la lista genera un evento con `Amount / cantidadDeOcurrenciasDelMes`; detalle = nombre de categoría + ` · ` + nombre del día en español (lunes…domingo).
  - `Days`: se ajustan los días al último día del mes (29–31 → 28/29/30/31 según corresponda) y se deduplican; cada fecha genera un evento con `Amount / cantidadDeFechas`; detalle = nombre de categoría +, si hay más de una fecha, ` · parte de {amount}` con formato `1.234,56 US$`-equivalente.
  - `Kind`: `expense` genera eventos tipo `expense`; `debt` tipo `debt`.
- Por cada cuenta activa de tipo tarjeta con `CutoffDay`/`DueDay`:
  - evento `cardCutoff` en el día de corte ajustado, nombre `Corte {cuenta}`, detalle `Fecha de corte`, monto nulo.
  - evento `cardPayment` en el día de pago ajustado, nombre `Pago {cuenta}`, detalle `Fecha límite de pago`, monto nulo.
- Orden: fecha, luego tipo (`debt`, `cardPayment`, `expense`, `cardCutoff`), luego nombre.
- Cada evento incluye: date, type, name, amount, detail, recurringRuleId, categoryId, defaultAccountId, cardAccountId, paid, paidTransactionId.
- Totales: `fixedTotal` = suma `Amount` de reglas activas `expense`; `debtTotal` = suma `Amount` de reglas activas `debt`; `monthlyCommitment` = suma de ambos.
- **Registrar pago** (`POST /api/calendar/pay`):
  - Body: `{ recurringRuleId, occurrenceDate, amount, fromAccountId, note? }`.
  - Valida regla activa, ocurrencia real de esa regla en ese mes, cuenta activa, monto > 0, categoría de la regla activa y que no exista pago para la ocurrencia.
  - Crea un movimiento `expense` con fecha = `occurrenceDate`, monto = `amount`, cuenta origen = `fromAccountId`, categoría = la de la regla, nota = la indicada o el nombre de la regla, `RecurringRuleId` y `OccurrenceDate`. Devuelve el movimiento creado.
  - Cuenta en presupuesto y totales como cualquier gasto.

Seed de reglas iniciales (cuando `Seed:Defaults=true` y `recurring_rules` está vacía; mapea a categorías existentes o fallback `Otros`/`Deudas`):

| Nombre | Tipo | Monto | Horario | Categoría |
|---|---|---|---|---|
| Gasolina | expense | 98.90 | días 9,20,25 con gasto y descuento por día (9: 35−2.10=32.90; 20: 40−4=36; 25: 40−10=30) | Transporte |
| Comida | expense | 50 | semana 2,4 (mar,jue) | Alimentación |
| Aporte Madre | expense | 200 | días 15,30 | Otros |
| Mantenimiento Vehículo | expense | 50 | día 15 | Transporte |
| Ahorro Empresarial | expense | 50 | día 30 | Ahorro |
| Internet | expense | 33 | día 24 | Servicios |
| Luz | expense | 35 | día 5 | Servicios |
| Internet móvil | expense | 13 | día 13 | Servicios |
| Gimnasio | expense | 30 | día 8 | Servicios |
| Spotify | expense | 4 | día 14 | Servicios |
| opencode | expense | 10 | día 25 | Servicios |
| Banco Agrícola | debt | 240 | día 30 | Deudas |
| BAC Préstamo | debt | 171 | día 3 | Deudas |
| BAC Extra | debt | 153.30 | día 3 | Deudas |
| Cuscatlán Extra 1 | debt | 57.67 | día 19 | Deudas |
| Cuscatlán Extra 2 | debt | 25.90 | día 19 | Deudas |

Totales derivados: fijos 573,90 + deudas 647,87 = **1.221,77 US$**.

## 4. API nueva

Todas requieren sesión.

### Reglas recurrentes

- `GET /api/recurring-rules?includeArchived=false` → `RecurringRuleDto[]` (name, kind, amount, categoryId, categoryName, accountId, accountName, days[], weekdays[], isArchived, dayAmounts[{ day, grossAmount, discount, total }], debtId, debtName).
- `POST /api/recurring-rules` `{ name, kind, amount?, categoryId, accountId?, days?, weekdays?, dayAmounts?, debtId? }` (`amount` se calcula si viene `dayAmounts`; `debtId` solo para `kind=debt` y deudas no tarjeta).
- `PUT /api/recurring-rules/{id}` mismo cuerpo.
- `POST /api/recurring-rules/{id}/archive` y `/restore`.

### Calendario

- `GET /api/calendar?from=yyyy-MM-dd&to=yyyy-MM-dd` → `{ events[], fixedTotal, debtTotal, monthlyCommitment }`.
- `POST /api/calendar/pay` `{ recurringRuleId, occurrenceDate, amount, fromAccountId?, note?, goalId? }` → `TransactionDto` (201). Para reglas de categoría `Ahorro` no requiere `fromAccountId`; crea/vincula un movimiento `savings` en Ahorro, aplica aporte a la meta (`goalId` obligatorio si hay varias metas activas) y reutiliza un ahorro sin vincular de la misma fecha si existe. Si la regla `debt` tiene `debtId`, el pago también se registra en esa deuda y recalcula su saldo.

### Reportes

- `GET /api/reports/summary?month=yyyy-MM` → `{ month, totalExpenses, totalIncome, net, totalPreviousExpenses, categories: [{ categoryId, categoryName, amount, previousAmount, variation }] }` (categorías con gasto en el mes o en el anterior; ordenadas por monto actual descendente).
- `GET /api/reports/evolution?to=yyyy-MM&months=12` → `{ items: [{ month, expenses, income, net }] }` (meses consecutivos terminando en `to`, incluye meses en cero; `months` 1–24).
- `GET /api/reports/cards?month=yyyy-MM` → `{ month, items: [{ accountId, name, debt, creditLimit, availableCredit, charges, payments }], totalDebt, totalCreditLimit, totalAvailableCredit, totalCharges, totalPayments }` (los totales de límite/disponible suman solo tarjetas con valor no nulo):
  - `charges` = gastos del mes con origen en la tarjeta.
  - `payments` = transferencias del mes con destino en la tarjeta.
  - `debt`, `creditLimit`, `availableCredit` = valores actuales de la cuenta.

### Deudas

- `GET /api/debts?includeArchived=false` → `DebtDto[]` con saldos calculados, interés acumulado, total y pagos con desglose.
- `GET /api/debts/analysis?extraMonthly=0` → `{ asOfDate, extraMonthly, totalBalance, totalMonthlyPayment, snowball: [{ rank, id, name, kind, annualRate, capitalBalance, accruedInterest, totalBalance, monthlyPayment, dueDay, payoffMonth, payoffDate }], projection, baseline }`.
- `POST /api/debts` / `PUT /api/debts/{id}` `{ name, kind, annualRate?, balance, balanceDate, monthlyPayment, dueDay }`; `POST /api/debts/{id}/archive` y `/restore`.
- `POST /api/debts/import-cards` → `{ imported, debts }`.
- `POST /api/debts/{id}/payments` y `PUT/DELETE /api/debts/{id}/payments/{paymentId}` `{ amount, date?, note? }` → pago aplicado con recálculo (pagos con `movementId` son de solo lectura en Deudas).
- `POST /api/debts/{id}/adjustments` `{ date?, newCapital, newAccruedInterest, note? }` → ajuste de saldo antes/después; `DELETE /api/debts/{id}/adjustments/{adjustmentId}` elimina y recalcula.

### Ahorro y metas

- `GET /api/savings` → `{ account, balance, movements[] }` con movimientos `savings` y ajustes de la cuenta Ahorro.
- `POST /api/savings/entries` y `/withdrawals` `{ amount, date?, note?, goalId? }` → `TransactionDto` creado; actualizan saldo de Ahorro y meta vinculada.
- `GET /api/savings-goals?includeArchived=false` → `SavingsGoalDto[]` con `savedAmount`, `remaining`, `progress`, `movements[]`.
- `POST /api/savings-goals` `{ name, targetAmount, targetDate? }`; `PUT /api/savings-goals/{id}` mismo cuerpo.
- `POST /api/savings-goals/{id}/archive` y `/restore`.
- `POST /api/savings-goals/{id}/contributions` y `/withdrawals` `{ amount, date?, note? }` → `SavingsGoalDto` actualizado (compatibilidad; la UI ya no los usa).

## 5. UI

- Navegación: Movimientos, Presupuesto, Tarjetas, **Deudas**, Ahorro, Calendario, **Reportes**, Configuración. En móvil (≤700 px) el menú superior se reemplaza por una barra inferior con Movimientos, Tarjetas, Deudas, Calendario y **Más** (hoja agrupada: Planificación → Presupuesto, Ahorro, Reportes; Sistema → Configuración), con la pestaña activa siempre visible y sin scroll horizontal.
- **Deudas** (`/deudas`): análisis bola de nieve (deudas normales y extrafinanciamientos) con simulador de pago extra, alta/edición/archivo de deudas, tarjetas en sección separada de ruleteo, pago adicional con recálculo legal y desglose interés/capital, **Ajustar saldo** con historial antes/después, historial de pagos (badge Calendario y solo lectura para pagos vinculados) y explicación de cálculo.
- **Calendario**: mismo diseño; eventos desde `/api/calendar`; KPIs desde totales del backend; botón **Registrar pago** en ocurrencias pendientes (modal con monto editable, cuenta de origen, nota; para reglas de categoría Ahorro oculta la cuenta, muestra la meta/selector si hay varias activas y avisa que no duplica un ahorro ya registrado en la fecha; fecha = la del evento); badge **Pagado** cuando corresponde; sección **Reglas recurrentes** debajo con listar/crear/editar/archivar/reactivar (nombre, tipo, monto, categoría de gasto, cuenta por defecto opcional, días del mes o días de la semana, y opción **Montos distintos por día** con filas día/gasto/descuento/total).
- **Reportes** (`/reportes`): selector de mes; tarjetas de totales; tabla de gasto por categoría con mes anterior, variación y botón Exportar CSV; evolución mensual (12 meses) con ingresos/gastos/neto; tabla de tarjetas del mes.
- **Ahorro**: saldo y movimientos propios; Entrada/Salida sin selector de cuenta (con selector de meta si hay varias activas) y actualización automática de la meta; sección **Metas de ahorro** con progreso, historial, editar, archivar/reactivar y ver archivadas.

## 6. Criterios de aceptación

1. Crear/editar/archivar reglas y ver el calendario actualizado sin tocar código; el seed reproduce los totales 573,90 + 647,87 = 1.221,77 (Gasolina por día con gasto/descuento: 32,90 + 36 + 30 = 98,90).
2. Registrar un pago desde el calendario crea un gasto visible en Movimientos, suma en el presupuesto del mes y marca la ocurrencia como pagada; no se puede pagar dos veces; borrar el movimiento la desmarca.
3. Reportes de resumen, evolución y tarjetas calculan bien con datos de varios meses; transferencias y ajustes no ensucian gastos/ingresos.
4. Entrada/Salida de ahorro no piden cuenta contraparte, mueven solo la cuenta Ahorro y actualizan la meta activa (aporte/retiro); editar o eliminar el movimiento recalcula la meta; archivar/reactivar metas funciona; no afecta otras cuentas, presupuesto ni totales.
5. Tests backend y frontend verdes; build y lint correctos; Fase 1 sigue funcionando.
