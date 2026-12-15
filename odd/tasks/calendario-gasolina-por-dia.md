# Calendario: Gasolina con gasto, descuento y total por día

- Objective: allow recurring day-of-month rules to define per-day gross amount and discount, compute total per day, show it in the calendar, and configure the gasoline rule as day 9: 35 − 2.10 = 32.90; day 20: 40 − 4 = 36; day 25: 40 − 10 = 30.
- Branch: `feat/calendario-gasolina-por-dia` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build && npm run lint`
- Specs: `docs/SPEC-FASE2.md` (actualizar)

## Specs

- S1: `RecurringRule` admite `dayAmounts: [{ day, grossAmount, discount }]` para días del mes; el total del día es `grossAmount − discount` y el `amount` mensual de la regla es la suma de los totales.
- S2: El calendario muestra cada ocurrencia con el total neto como monto y el detalle `Nombre · gasto X US$ · descuento Y US$` (si no hay descuento: `Nombre · gasto X US$`); los totales fijos/compromiso mensual usan la suma neta.
- S3: Validaciones: días 1–31 sin repetir, gasto > 0, descuento ≥ 0 y < gasto, `dayAmounts` solo con días del mes (no con días de la semana); reglas viejas con `days` + `amount` siguen funcionando con reparto igual.
- S4: Seed por defecto de Gasolina = días 9, 20, 25 con (35, 2.10), (40, 4), (40, 10); migración actualiza la regla `Gasolina` existente de días 9,20,25 al mismo esquema (total mensual 98.90).
- S5: UI de reglas: al editar/crear una regla de días del mes se puede activar «Montos distintos por día (con descuento)», editando filas día/gasto/descuento/total con agregar/quitar; la lista de reglas indica montos por día; el registro de pago sigue precargando el total neto.

## Tasks

- T1 | S1, S2, S3, S4 | inline | done | Backend: `DayAmountsJson`, DTO/request/validaciones, `RuleSchedule`, seed Gasolina y migración `Phase4GasolineDayAmounts`; tests 17/17 y migración verificada sobre DB legacy
- T2 | S5 | inline | done | Frontend: `dayAmounts` en tipos, modal con filas día/gasto/descuento/total, lista y nota dinámica; tests 11/11, build y lint OK; verificado en local desktop/móvil
- T3 | S4, S5 | inline | done | Imagen reconstruida y contenedor recreado (`healthy`); migración aplicada en producción; verificado por API y Playwright

## Log

### L1 — Pedido (verbatim)

ayudame ajustando esto en el calendario para gasolina: dia-gasto-descuento-total
9-35-2.1-32.9
20-40-4-36
25-40-10-30 asi es como realizo el gasto o cuando voy a cargar gasolina.

### L2 — Análisis

- Hoy `recurring_rules` solo tiene `Amount` y `DaysCsv`: Gasolina 100 en días 9,20,25 se reparte en 33,33 cada día, sin descuento.
- Se agrega `DayAmountsJson` (JSON opcional con día, gasto y descuento) sin romper reglas existentes; `RuleSchedule` usa los montos por día si existen y si no reparte el monto como antes.
- La migración reconvierte la regla seed `Gasolina` (días 9,20,25) a los valores indicados; producción conserva el resto de reglas.

### L3 — Verificación (2026-12-15)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 17/17. Tests: seed Gasolina con montos por día (32,90 / 36 / 30), detalle `gasto/descuento`, totales 573,90 + 647,87 = 1.221,77; CRUD con `dayAmounts`, limpieza al editar sin montos por día y validaciones (día duplicado/fuera de rango, descuento ≥ gasto, mezcla con días de semana).
- Migración `Phase4GasolineDayAmounts` probada sobre DB SQLite en Phase3 con regla Gasolina 100 días 9,20,25: queda Amount 98.9 y JSON con gasto/descuento.
- Frontend: `npm test` → 11/11; `npm run build` OK; `npm run lint` exit 0 (sin warnings nuevos). Test nuevo edita filas de Gasolina y verifica payload `dayAmounts` y monto neto 98.
- Playwright local desktop/móvil: eventos Gasolina con 32,90/36/30 US$ y detalle gasto/descuento, compromiso 1.221,77 US$, modal con 3 filas y totales, sin overflow horizontal. `docs/SPEC-FASE2.md` actualizado.

### L4 — Despliegue y verificación en producción (2026-12-15)

- Imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` recreado en `infra_proxy-net` conservando `/data`, `.env` y DataProtection; estado `healthy`, `/health/ready` OK, HTTPS `200` con assets nuevos (`index-BPhiUu83.js`, `index-CuZVGTXQ.css`).
- Regla productiva `Gasolina`: `amount` 98.9, días `[9,20,25]`, `dayAmounts` (9: 35/2.10/32.90; 20: 40/4/36; 25: 40/10/30).
- Calendario productivo: eventos 9 dic 32.90 (detalle `Transporte · gasto 35,00 US$ · descuento 2,10 US$`), 20 dic 36.00 y 25 dic 30.00; totales fijos 573.90 + deudas 647.87 = compromiso 1,221.77 US$.
- Playwright en producción (sin mutar datos): calendario muestra la nota dinámica de Gasolina, la regla «Días 9, 20, 25 · montos por día», y el modal de edición abre con las 3 filas (9/35/2.1, 20/40/4, 25/40/10) y totales 32,90 / 36,00 / 30,00; sin overflow horizontal.
