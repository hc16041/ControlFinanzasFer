# Ahorro automático a metas y entradas/salidas sin cuenta obligatoria

- Objective: make savings entries/withdrawals update the active savings goal automatically, and remove the required source/destination account from Ahorro so entries do not push a cash/bank account negative.
- Branch: `feat/ahorro-metas-auto` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build`
- Specs: `docs/SPEC-FASE2.md` (actualizada)

## Specs

- S1: `Entrada` en Ahorro registra un movimiento `savings` directo sobre la cuenta Ahorro (sin cuenta de origen obligatoria, sin afectar efectivo/banco) y se aplica automáticamente como aporte a la meta de ahorro activa (si hay una sola; si hay varias, el usuario elige en el modal).
- S2: `Salida` en Ahorro registra un movimiento `savings` directo desde la cuenta Ahorro (sin cuenta destino obligatoria) y disminuye la meta asociada (sin dejarla negativa; si la meta tiene menos ahorrado, baja hasta 0).
- S3: Editar o eliminar un movimiento `savings` desde Movimientos recalcula/revierte el movimiento de meta vinculado; borrar la entrada/salida libera el monto de la meta.
- S4: Los movimientos `savings` no afectan presupuesto, totales de gasto/ingreso, ni otras cuentas; se muestran como "Ahorro" en Movimientos con signo y edición soportada.
- S5: Migración: los `Transfer` históricos entre una cuenta y Ahorro pasan a `savings` de un solo lado (dejan de debitar/creditar la cuenta origen/destino). No se generan aportes históricos nuevos a metas (se conserva lo ya registrado).
- S6: UI Ahorro: modal sin selector de cuenta, con selector de meta cuando corresponde y meta preseleccionada si hay una sola activa; se quitan los botones manuales Aportar/Retirar de las tarjetas de meta; el historial muestra los movimientos automáticos.
- S7: Tests backend/frontend, build, migración y redeploy con verificación en producción (la cuenta "Ahorro FAE" deja de estar negativa).

## Tasks

- T1 | S1, S2, S3, S4, S5 | inline | done | Backend: tipo `savings`, `MovementId` en meta, validaciones, SavingsService/TransactionService, migración `Phase3SavingsAutoLink`; tests 16/16 y migración verificada sobre DB legacy
- T2 | S6, S7 | inline | done | Frontend: modal Ahorro sin cuenta y con meta, metas sin aportes manuales, Movimientos/MovementForm con tipo Ahorro; tests 10/10, build y lint OK
- T3 | S7 | inline | done | Imagen reconstruida y contenedor recreado (`healthy`); migración aplicada en producción; verificado por API y Playwright

## Log

### L1 — Pedido (verbatim)

un cambio, se configuro la meta de ahorro y se registraron luego en ahorro los ahorros de cada mes, pero en meta se tuvo que agregar el aporte aparte, entonces quisiera que cada vez que se agregue un ahorro nuevo se agregue como aporte a la meta e igual cuando se saque dinero se disminuya de la meta.

otro detalle como en ahorro pedia una cuenta, vaya ya se agrego y todo, se agrego un ahorro y eso, pero en la cuenta aparece negativo, la agregue "ahorro fae" tipo efectivo, que sera?, modifica eso.

### L2 — Diagnóstico

- Producción: cuenta `Ahorro FAE` (cash) en `-200` por 4 entradas de Ahorro de 50 c/u; cuenta `Ahorro` en 200; meta `Ahorro Por Inercia` con aporte manual de 200. Las entradas de Ahorro no actualizaban la meta.
- Solución: entradas/salidas de Ahorro pasan a ser movimientos propios de la cuenta Ahorro (sin cuenta contraparte), con vínculo automático a la meta; migración convierte los 4 transfers históricos y deja `Ahorro FAE` en 0 (se conserva el aporte manual de 200 en la meta para no duplicar).

### L3 — Verificación (2026-12-15)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 16/16. Nuevos tests: entrada/salida sin cuenta y sin afectar banco/presupuesto/totales; meta única automática con reconciliación al editar/eliminar y tope en cero; múltiples metas exige `goalId`.
- Migración `Phase3SavingsAutoLink` probada sobre DB SQLite en estado Phase2 con 4 transferencias FAE→Ahorro, 1 retiro Ahorro→Banco y 1 transferencia ajena: las 4 entradas y el retiro pasan a `Savings` de un solo lado, la transferencia ajena queda intacta, `Ahorro FAE` queda en 0.
- Frontend: `npm test` → 10/10; `npm run build` OK; `npm run lint` exit 0 (solo warnings preexistentes). Tests nuevos: modal de Ahorro sin cuenta y con meta única; edición de movimiento `savings` preservando el lado de la cuenta Ahorro.
- `docs/SPEC-FASE2.md` actualizado (sección 2C, modelo 2.3, endpoints de ahorro/metas, UI y criterio de aceptación 4). No se tocó `styles.css` ni el rediseño visual.

### L4 — Despliegue y verificación en producción (2026-12-15)

- Imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` recreado en `infra_proxy-net` conservando `/data`, `.env` y DataProtection; estado `healthy`, `/health/ready` OK, HTTPS `200` con assets nuevos (`index-C-mXGY2U.js`, `index-CgEftU_P.css`).
- Datos productivos tras la migración: `Ahorro FAE` = `0,00 US$` (antes `-200`), `Ahorro` = `200,00 US$`, meta `Ahorro Por Inercia` con `200,00 US$` guardados (se conserva el aporte manual), 4 movimientos históricos convertidos a tipo `savings`.
- Playwright en producción (sin mutar datos): `/ahorro` muestra saldo 200, solo botones Entrada/Salida y metas con Historial/Editar/Archivar (sin Aportar/Retirar); el modal de Entrada no pide cuenta y muestra «Se aplicará automáticamente a la meta «Ahorro Por Inercia»»; `/movimientos` incluye filtro `savings` y filas «Aporte a la meta · Ahorro» con signo; overflow horizontal 0.
