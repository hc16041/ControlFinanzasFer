# Control de deudas: análisis bola de nieve y pagos adicionales legales

- Objective: add an analysis of current debts with annual interest rates, order them by the snowball method, recalculate each debt when an additional payment movement is added under Salvadoran consumer-credit rules (dates + payment allocation), and provide a new "Deudas" module to control it.
- Branch: `feat/control-deudas` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build && npm run lint`
- Specs: `docs/analisis-deudas-bola-nieve.md`, `docs/SPEC-FASE2.md` (actualizar)

## Specs

- S1: Backend domain `Debt` (`normal`, `card`, `extrafinanciamiento`), optional `annualRate`, capital balance + `balanceDate`, monthly payment, due day, optional linked card account, and `DebtPayment` ledger (`amount`, `date`, `note`).
- S2: Interest calculation per Salvadoran law: simple interest on daily capital balances using calendar year base 365/366 and actual elapsed days; no capitalization of interest or charges; payments allocated first to accrued interest and then to capital (Ley del Sistema de Tarjetas de Crédito arts. 17, 18, 22; Ley de Protección al Consumidor art. 12). Extra payments have no prepayment penalty (Ley Contra la Usura art. 13-B). `extrafinanciamiento` is tracked as a separate debt from the card's normal balance (Ley de Tarjetas art. 18 lit. d).
- S3: Adding/editing/deleting an additional payment recalculates the debt state chronologically from `balanceDate` to today, returning the breakdown (interest applied, capital applied, unapplied, resulting capital/interest) and rejecting dates outside `balanceDate..today` or payments exceeding the debt.
- S4: Snowball analysis endpoint orders active debts ascending by current total balance (capital + accrued interest), supports an `extraMonthly` amount, and projects payoff months/date, total interest, total paid and comparison vs baseline; rolling payments when a debt is paid off. Missing rates (null) are treated as 0% but flagged as pending in DTO/UI.
- S5: `POST /api/debts/import-cards` imports active card accounts with debt > 0 that are not linked yet, using account debt as initial balance, today as balance date, due day from account, rate/monthly payment pending (null/0).
- S6: New `/deudas` page in nav: analysis strip with snowball order, extra monthly simulator, debt list with rate/balance breakdown, add/edit/archive debts, add additional payment modal with legal note, payment history with breakdown and delete; import cards button; responsive/sober design consistent with the app.
- S7: Analysis document `docs/analisis-deudas-bola-nieve.md` with current production snapshot, snowball ordering, legal basis (with sources), formulas and missing-data notes. Tests backend/frontend, build/lint, deploy and production verification.

## Tasks

- T1 | S1, S2, S3, S4, S5 | inline | done | Backend: entidades/migración `Phase5Debts`, `DebtCalculator`, `DebtService`, endpoints `/api/debts`; tests 25/25
- T2 | S6, S7 | inline | done | Frontend: página `/deudas`, nav, API/tipos, CSS, modal de deuda y pago adicional; `docs/analisis-deudas-bola-nieve.md`; tests 16/16, build y lint OK
- T3 | S7 | inline | done | Imagen reconstruida y contenedor recreado (`healthy`); migración `Phase5Debts` aplicada; 7 tarjetas importadas al módulo; verificado por API y Playwright

## Log

### L1 — Pedido (verbatim)

Generame primero un analisis donde tengamos las deudas, con sus interes anuales, las ordenemos para ejecutar el metodo de bola de nieve, haciendo que agregando el movimiento de pago adicional a la deuda se haga un recalculo de la deuda segun la legislacion salvadoreña, segun las fechas y la forma de abono para deudas normales como deudas de extrafinanciamiento, entonces necestio luego de eso crear una opcion adicional para llevar ese control, igual relacionado a las deudas.

### L2 — Diagnóstico e investigación

- Producción (2026-12-16): 7 tarjetas con deuda total 13.614,97 US$ (Niu 1.097,98; UNO 1.382,37; Agrícola Gold 1.506,20; BAC 1.537,66; EMMA Credicomer 1.816,63; One 2.990,48; Agrícola Platinum 3.283,65) y 5 reglas de deuda por 647,87 US$/mes (Banco Agrícola 240, BAC Préstamo 171, BAC Extra 153,30, Cuscatlán Extra 1 57,67, Cuscatlán Extra 2 25,90) sin saldo de capital ni tasa en la app.
- La app no guarda tasas anuales ni permite pagos adicionales sobre deudas; se agrega módulo nuevo sin tocar saldos de cuentas existentes.
- Base legal: Ley del Sistema de Tarjetas de Crédito (D.L. 181/2009) arts. 17 (interés solo sobre capital, no capitalizable), 18 (prelación del pago: intereses, comisiones/recargos, capital; literal d extrafinanciamiento con cuota separada), 20 (mora solo sobre capital vencido; sin doble cargo), 22 (interés simple sobre saldos diarios de capital, base año calendario, días efectivamente transcurridos); Ley de Protección al Consumidor art. 12 (saldos diarios, sin interés sobre intereses/comisiones, mora sobre capital vencido máximo 5% anual); Ley Contra la Usura art. 13-B (sin penalidad por pago anticipado).
- Las tasas exactas de cada producto deben tomarlas del contrato/estado de cuenta; el módulo las deja editables (vacías = pendiente, interés 0 para el cálculo hasta configurarlas) y el análisis muestra sensibilidad por rango.

### L3 — Verificación (2026-12-16)

- Backend: `dotnet test backend/ControlFinanzas.sln` → 25/25. Tests nuevos en `DebtTests.cs`: interés simple diario con año bisiesto; pago adicional con desglose interés/capital, edición y eliminación con recálculo; validación de fechas/pago excedido/fecha de saldo posterior a pagos; extrafinanciamiento separado y tasa pendiente; importación de tarjetas sin duplicados; análisis bola de nieve con y sin pago extra (meses 3 → 2, fecha de liquidación) y detección de deuda no amortizable.
- Frontend: `npm test` → 16/16; `npm run build` OK; `npm run lint` exit 0 (solo warnings preexistentes). Tests nuevos: página Deudas con análisis, tasa pendiente, desglose de pago y recálculo con pago extra; modal de pago adicional enviando POST; smoke de navegación con Deudas.
- `docs/analisis-deudas-bola-nieve.md` y `docs/SPEC-FASE2.md` actualizados.

### L4 — Despliegue y verificación en producción (2026-12-16)

- Imagen `control-finanzas-fer:local` reconstruida y contenedor `control-finanzas-fer` recreado en `infra_proxy-net` conservando `/data`, `.env` y DataProtection; estado `healthy`, `/health/ready` OK, HTTPS `200` con assets nuevos (`index-B2auC9TE.js`, `index-B1ipCqYM.css`).
- Migración `Phase5Debts` aplicada; `POST /api/debts/import-cards` importó las 7 tarjetas activas con deuda (total 13.614,97 US$) con tasa y pago mensual pendientes de configurar; el orden bola de nieve devuelto por `GET /api/debts/analysis` coincide con el documento: Niu, UNO, Agrícola Gold, BAC, EMMA Credicomer, One, Agrícola Platinum.
- Playwright en producción (sin mutar pagos): `/deudas` muestra «Análisis bola de nieve», las 7 deudas en orden con saldo y «Tasa pendiente», aviso de cuota/tasa sin configurar, y el bloque «Cómo se calcula»; en móvil 430×932 sin overflow horizontal, inputs 16 px y botones >=44 px; nav con Deudas visible. Los demás contenedores siguen intactos.

### L5 — Ajuste de alcance (2026-12-16)

- Aclaración del usuario: las tarjetas de crédito no se trabajan con bola de nieve sino con **ruleteo** (mover dinero entre tarjetas para pagar tarjetas); la bola de nieve aplica solo a las demás deudas (normales y extrafinanciamientos), donde agregará los intereses.
- Cambio: `GET /api/debts/analysis` excluye deudas `card` del orden, totales y proyección; la página `/deudas` separa «Deudas en bola de nieve» de «Tarjetas de crédito (ruleteo)» (sin acción de pago adicional en tarjetas), y la sección legal/documentación lo aclara. Sin migración de datos.
- Tests actualizados: backend 25/25 (el test de bola de nieve incluye una tarjeta y verifica que queda fuera); frontend 16/16 (sección de tarjetas separada sin pago adicional).