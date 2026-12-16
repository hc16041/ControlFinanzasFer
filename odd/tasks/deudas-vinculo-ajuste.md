# Deudas: vínculo con pagos del calendario y ajuste de saldo

- Objective: link calendar debt rules to debt profiles so marking a debt occurrence as paid updates the linked debt ledger, and add a per-debt balance adjustment that reconciles to the bank's real capital/accrued interest as of a date without losing history.
- Branch: `feat/deudas-vinculo-ajuste` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build && npm run lint`
- Specs: `docs/SPEC-FASE2.md`, `docs/analisis-deudas-bola-nieve.md` (actualizar)

## Specs

- S1: `RecurringRule` gains optional `DebtId` (only for `kind=debt`, linked to a non-card active debt). API DTO returns `debtId`/`debtName`; UI RuleModal lets selecting a linked debt and shows it in the rules list.
- S2: When `POST /api/calendar/pay` pays a linked debt rule, it still creates the expense movement and marks the occurrence paid, and atomically registers a `DebtPayment` linked to that movement (`MovementId`) on the debt; effective debt payment date = occurrence date if not future else today. Debt balance/accrued/total recalculates. Unlinked debt rules keep old behavior.
- S3: Deleting the calendar-originated movement removes its linked `DebtPayment` (debt recalculates); editing the movement amount/date/note keeps the linked payment in sync (validating debt date range and balance). Debt payments with `MovementId` are read-only in Deudas UI/API (edit/delete from Movimientos).
- S4: New `DebtAdjustment` ledger events (`date`, `previous/new capital`, `previous/new accrued interest`, `note`) per debt: `POST /api/debts/{id}/adjustments` reconciles the debt to real bank values as of a date (<= today, >= balanceDate) and `DELETE /api/debts/{id}/adjustments/{adjustmentId}` removes it; duplicate/no-change adjustments rejected. Ledger recalculates payments/adjustments chronologically; adjustments do not capitalize interest.
- S5: Deudas UI: "Ajustar saldo" modal per non-card debt with date, real capital, real accrued interest, note; adjustments shown in history with before/after and delete action; calendar-linked payments show a "Calendario" badge without edit/delete actions.
- S6: Tests backend/frontend, build/lint, deploy, link production debt rules to debt profiles, verify calendar payment behavior without mutating production payments, push repo.

## Tasks

- T1 | S1, S2, S3 | inline | done | Backend `RecurringRule.DebtId`, `DebtPayment.MovementId`, migración `Phase6DebtLinksAndAdjustments`, validación/DTO, pago de calendario vinculado y sincronización al editar/eliminar movimiento
- T2 | S4 | inline | done | Backend `DebtAdjustment`, ledger cronológico con ajustes, endpoints POST/DELETE, validaciones y tests 28/28
- T3 | S5, S6 | inline | done | Frontend Deudas adjustment UI/payment badge, Calendar rule link UI/payment hint; tests 17/17, build/lint OK; docs actualizados; desplegado y 5 reglas de producción vinculadas vía API

## Log

### L1 — Pedido (verbatim)

consulta, cuando le demos pagar a la deuda, se ira actualizando el saldo de cada deuda?, tambien luego quisiera tener una opcion de ajuste para cada deuda, porque puede que en verdad los bancos tengan otros calculos y no sean los mismos que llevemos nosotros

respuesta aclaratoria: es de agregar ese vinculo entonces

### L2 — Decisión

- Hoy `Registrar pago` del calendario crea gasto y marca pagado, pero no toca Deudas; se agrega vínculo opcional `RecurringRule.DebtId` con `DebtPayment.MovementId` para mantener sincronía y borrar/editar desde Movimientos.
- Se agrega `DebtAdjustment` para reconciliar contra el banco: fija capital e interés acumulado reales a una fecha y recalcula en adelante; conserva historial y permite eliminar el ajuste.
- Producción: se vincularán las 5 reglas de deuda existentes con sus 5 deudas cargadas (por nombre/monto) tras desplegar; no se simularán pagos en producción.

### L3 — Verificación (2026-12-16)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 28/28. Tests nuevos: regla de deuda vinculada actualiza deuda y banco al pagar, sincroniza al editar movimiento, revierte al eliminar, pagos vinculados rechazan edición/eliminación desde Deudas; validación de vínculo solo para kind debt/no tarjeta; ajuste de saldo fija capital/interés reales, guarda antes/después, recalcula pagos posteriores, elimina y revierte, rechaza sin cambios y fechas inválidas.
- Frontend: `npm test` → 17/17; `npm run build` OK; `npm run lint` exit 0 (solo warnings preexistentes). Tests nuevos: modal Ajustar saldo envía capital/interés/nota; fixtures actualizados con movimientos vinculados/ajustes.
- `docs/SPEC-FASE2.md` y `docs/analisis-deudas-bola-nieve.md` actualizados.

### L4 — Despliegue y verificación en producción (2026-12-16)

- Imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` recreado conservando `/data`, `.env` y DataProtection; migración `Phase6DebtLinksAndAdjustments` aplicada; `healthy`, `/health/ready` OK, HTTPS `200`, assets nuevos `index-HRtLjIZ0.js` / `index-B1ipCqYM.css`.
- Vínculos creados en producción (5/5 reglas `debt`): BAC Extra → Bac extrafinanciamiento; BAC Préstamo → Bac Préstamo; Banco Agrícola → BA Préstamo; Cuscatlán Extra 1 → Cusca Extra 1; Cuscatlán Extra 2 → Cusca extra 2. Totales del calendario siguen 573,90 + 647,84 = 1.221,74; deudas no-tarjeta 27.760,65.
- Playwright en producción (sin registrar pagos): `/deudas` muestra 5 botones «Ajustar saldo», el modal abre con fecha de hoy, capital/interés reales precargados y total resultante; `/calendario` lista las 5 reglas con «Deuda: …» y el modal de pago de Banco Agrícola avisa que también se registrará en «BA Préstamo»; sin overflow. Resto de contenedores intactos.
