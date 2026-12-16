# Calendario: pagar reglas de categoría Ahorro desde Ahorro

- Objective: when a calendar occurrence of a rule in category `Ahorro` (e.g. Ahorro Empresarial) is marked as paid, register a savings entry into Ahorro linked to the rule occurrence and automatically apply it to the savings goal; if a savings entry already exists on that date (e.g. Dec 30 added manually), link it instead of duplicating it. Next month's occurrence creates a new entry.
- Branch: `feat/calendario-pago-ahorro` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build && npm run lint`
- Specs: `docs/SPEC-FASE2.md` (actualizar)

## Specs

- S1: `POST /api/calendar/pay` para una regla cuya categoría sea `Ahorro` (case-insensitive): no exige cuenta de origen; si no existe un ahorro en esa fecha, crea un movimiento `savings` de entrada a la cuenta Ahorro vinculado a `RecurringRuleId` + `OccurrenceDate`, con el monto pagado, y lo aplica como aporte a la meta de ahorro activa (si hay varias metas activas, requiere `goalId`).
- S2: Si ya existe un movimiento `savings` de entrada a Ahorro en la fecha de la ocurrencia sin regla vinculada (por ejemplo el registro manual del 30 de diciembre), el pago reutiliza ese movimiento: le asigna regla + fecha de ocurrencia, marca la ocurrencia como pagada, no crea otro movimiento de ahorro y no altera la meta.
- S3: El mes siguiente (u otra fecha sin ahorro existente) crea un nuevo movimiento de ahorro y aporte a la meta. Las reglas de pago normales siguen igual (gasto con cuenta de origen); los movimientos de ahorro no cuentan como gasto/presupuesto.
- S4: Modal de pago del calendario: para reglas de categoría Ahorro oculta «Cuenta de origen», muestra la meta (selector si hay varias activas; aviso si hay una) y un aviso de que se sumará a Ahorro sin duplicar si ya existe en la fecha; para reglas normales conserva cuenta de origen obligatoria.
- S5: Tests backend/frontend, build/lint, despliegue y verificación en producción sin duplicar el ahorro del 30 de diciembre.

## Tasks

- T1 | S1, S2, S3 | inline | done | Backend: rama Ahorro en `CalendarService.PayOccurrenceAsync`, reutilización de ahorro sin vincular, aporte a meta y rollback; tests 19/19
- T2 | S4 | inline | done | Frontend: `PayCalendarRequest.goalId`, modal condicional (sin cuenta, meta/selector, aviso), carga de metas en Calendario; tests 14/14, build y lint OK
- T3 | S4, S5 | inline | done | Imagen reconstruida y contenedor recreado (`healthy`); assets nuevos servidos; verificado por API y Playwright en producción

## Log

### L1 — Pedido (verbatim)

ahora una mejora adicional vaya en el calendario uno puede dar a pagar x cosa, por ejemplo en ahorro empresario que es categoria ahorro, quisiera que cuando se pague de ahi se agregue a ahorro y que igual disminuya en la meta, para este mes el 30 de diciembre ya habia agregado el registro en ahorro, bueno validar que aunque le de pagar en el calendario, no agregue el registro a ahorro, pero el siguiente mes si.

### L2 — Diagnóstico

- Producción: regla `Ahorro Empresarial` (50 US$, día 30, categoría `Ahorro`) con evento del 2026-12-30 pendiente; ya existe un movimiento `savings` del 2026-12-30 por 50 US$ sin regla vinculada (registrado manualmente desde Ahorro), además de los de sep/oct/nov.
- Hoy «Registrar pago» crea un gasto normal con categoría Ahorro y no mueve la cuenta Ahorro ni la meta.
- Solución: para reglas de categoría `Ahorro`, el pago crea/reutiliza un movimiento `savings` en la cuenta Ahorro vinculado a la ocurrencia; si hay un ahorro sin vincular en la fecha, se adopta sin crear otro ni tocar la meta; si no existe, se crea y se registra el aporte automático a la meta. El modal pide meta solo si hay varias activas y no pide cuenta de origen.

### L3 — Verificación (2026-12-15)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 19/19. Tests nuevos: pagar Ahorro Empresarial crea `savings` + aporte a meta, no exige cuenta ni suma gasto/presupuesto, mes siguiente crea otro; pago con ahorro manual previo en la fecha reutiliza el mismo movimiento (mismo id) sin duplicar saldo/meta/movimientos, y el mes siguiente sí crea uno nuevo; múltiples metas exigen `goalId` y hacen rollback si falta.
- Frontend: `npm test` → 14/14; `npm run build` OK; `npm run lint` exit 0 (solo warnings preexistentes). Tests nuevos del modal: oculta cuenta para Ahorro, envía meta única/`goalId` y exige elegir meta con varias; conserva cuenta obligatoria en reglas normales.
- `docs/SPEC-FASE2.md` actualizado (calendario, API pay y UI).

### L4 — Despliegue y verificación en producción (2026-12-15)

- Imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` recreado en `infra_proxy-net` conservando `/data`, `.env` y DataProtection; estado `healthy`, `/health/ready` OK, HTTPS `200` con assets nuevos (`index-UshuJutU.js`, `index-CuZVGTXQ.css`).
- Verificación productiva de solo lectura (sin marcar el pago del 30/12): sigue existiendo un único movimiento `savings` del 2026-12-30 por 50 US$ (sin regla vinculada), saldo Ahorro 200 US$, meta `Ahorro Por Inercia` con 200 US$ y 1 movimiento, y el evento `Ahorro Empresarial` del 30/12 pendiente. Al pulsar «Registrar pago» se vinculará ese movimiento (mismo id) sin crear otro ni modificar meta/saldo; el 30/01/2027 creará uno nuevo con aporte.
- Playwright en producción: el modal `Registrar pago · Ahorro Empresarial` muestra solo Monto y Nota (sin Cuenta de origen), con avisos de meta única `Ahorro Por Inercia` y de no duplicar si ya existe ahorro en la fecha; monto precargado 50.
