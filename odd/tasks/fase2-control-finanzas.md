# Fase 2 — Control Finanzas Fer

- Objective: implement Phase 2 (calendar connected to DB with recurring rules + pay action, reports, savings goals) following `docs/SPEC-FASE2.md`, preserving Phase 1 behavior.
- Branch: `feat/fase2-control-finanzas` | Delivery strategy: `ask-on-risk` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test`
- Spec: `docs/SPEC-FASE2.md`

## Specs

- S1: Reglas recurrentes (`recurring_rules`) editables: nombre, tipo expense/debt, monto, categoría de gasto, cuenta por defecto opcional, días del mes (1-31) o días ISO de semana (1-7); archivar/restaurar; seed con los datos actuales del calendario (fijos 575 + deudas 647,87 = 1.222,87).
- S2: Calendario generado en backend desde reglas activas + tarjetas; eventos con monto, detalle, vínculo, estado pagado; endpoint `/api/calendar`; clamp de fin de mes y reparto de montos.
- S3: Registrar pago desde el calendario: crea gasto con `RecurringRuleId` + `OccurrenceDate`, categoría de la regla, cuenta elegida; no duplica (`ALREADY_PAID`); borrar el movimiento libera la ocurrencia.
- S4: Reportes backend/UI: resumen mensual por categoría vs mes anterior (+ CSV), evolución 12 meses, resumen de tarjetas (deuda, límite, disponible, gastos, pagos).
- S5: Metas de ahorro: CRUD, archivar/restaurar, aportes/retiros con historial, validación de sobregiro, progreso/restante; no afecta cuentas/presupuesto.
- S6: Frontend: Calendario con API + registro de pago + administración de reglas; página Reportes en nav; sección Metas en Ahorro; textos español neutro.
- S7: Calidad: migración EF, tests backend y frontend, build, lint, docs y verificación.

## Tasks

- T1 | S1, S2, S3 | inline | done | `af27c4e` (entidades/migración `Phase2CalendarReportsGoals`, `RecurringRuleService`, `CalendarService`, `/api/recurring-rules`, `/api/calendar`, `/api/calendar/pay`, seed 16 reglas, tests)
- T2 | S4, S5 | inline | done | `af27c4e` (`ReportService` + `/api/reports/*`, `SavingsGoalService` + `/api/savings-goals/*`, tests)
- T3 | S6 | inline | done | `c19ea19` (cliente API, Calendario desde backend con Registrar pago y administración de reglas)
- T4 | S4, S5, S6 | inline | done | `c19ea19` (página Reportes con CSV, metas de ahorro en Ahorro, nav y tests)
- T5 | S7 | inline | done | verificación final, docs y despliegue

## Log

### L1 — Pedido (verbatim)

cual seria la fase 2?

### L2 — Autorización (verbatim)

continua entonces, luego necesito que me hagas el despliegue, para el backend, frontend y base, asi para poder ingresar ya desde la web, generarle el dns en duckdns, agregale el https, todo lo que haga falta, ingresa, busca las credenciales en memoria de los demas chats, si necesitas algo me indicas que pasos a seguir.

### L3 — Decisiones

- Se implementan 2A (calendario/reglas/pago), 2B (reportes) y 2C (metas); 2D (plantilla automática, anual, recordatorios) queda diferido.
- La ocurrencia pagada se deriva del movimiento vinculado (`RecurringRuleId` + `OccurrenceDate`), sin tabla extra de estado.
- Las metas de ahorro son seguimiento de asignación (aportes/retiros) y no mueven cuentas ni presupuesto.
- Calendario: el backend genera eventos y totales; el frontend solo muestra y permite pagar/administrar reglas.
