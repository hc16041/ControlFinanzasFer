# Fase 1 — Control Finanzas Fer

- Objective: build the complete Phase 1 of the new standalone app `control-finanzas-fer` (movements, budget, cards, savings, calendar, settings, auth) following `docs/SPEC.md`.
- Branch: `feat/fase1-control-finanzas` | Delivery strategy: `ask-on-risk` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test`
- Spec: `docs/SPEC.md`

## Specs

- S1: Proyecto nuevo e independiente `control-finanzas-fer`, fuera de `finanzas-personales-sv`; stack .NET 10 + React/Vite + SQLite; no extender la app anterior.
- S2: Login de dueño único con cookie de sesión, logout, `/api/auth/me`, rutas protegidas.
- S3: Cuentas (`cash`, `bank`, `card`, única `savings`) y categorías; seed inicial con las 7 tarjetas del calendario, "Ahorro" y categorías por defecto.
- S4: Movimientos `expense`, `income`, `transfer`, `adjustment`; crear/editar/eliminar con validación; pago de tarjeta = transferencia; ajuste manual de saldo/deuda como movimiento trazable.
- S5: Saldos, deuda de tarjeta y disponible calculados desde movimientos + saldo inicial; próximo corte/pago.
- S6: Presupuesto mensual por categoría vs. gastado real (incluye compras con tarjeta, excluye transferencias/ajustes/ingresos); copiar mes anterior sin pisar; avisos 80/100 %.
- S7: Ahorro simple: cuenta "Ahorro" con entradas y salidas (transferencias desde/hacia cash/bank), saldo y listado.
- S8: Calendario como puerto funcional del HTML actual (datos fijos y deudas del calendario, tarjetas desde cuentas, KPIs calculados).
- S9: UI simple en español, 6 secciones + login, responsive, tema claro/oscuro; errores en español.
- S10: Reportes, metas y calendario conectado a reglas recurrentes quedan para Fase 2 (no implementar).
- S11: Calidad: tests backend y frontend, build de producción, README, scripts de inicio y respaldo.

## Tasks

- T1 | S1, S2, S3 | inline | Scaffold repo, solución .NET, EF Core SQLite + migraciones, auth cookie, health, seed | pending
- T2 | S4, S5, S6, S7 | inline | Servicios y endpoints backend (accounts, categories, transactions, adjustments, budgets, savings) + tests | pending
- T3 | S9, S2, S3 | inline | Frontend base (Vite, estilos, auth, layout/nav), Movimientos y Configuración + tests | pending
- T4 | S5, S6, S7, S9 | inline | Pantallas Presupuesto, Tarjetas y Ahorro + tests | pending
- T5 | S8, S10, S11 | inline | Pantalla Calendario, README, scripts, Dockerfile, verificación final | pending

## Log

### L1 — Pedido original (verbatim)

Necesito que me generes un analisis para una pequeña aplicacion que ira creciendo, ya tenemos las de finanzas, que la verdad ninguna me ha terminado de convencer, vaya ahorita tenemos el html de calendario, esta bien para saber los proximos pagos, ahora necesito registrar los gastos, pagos, transacciones de todo tipo, solo de momento el registro, necesito llevar un presupuesto, llevar control de las tarjetas de credito, pero necesito que sea sencillo, los gastos o ingresos que puedan ser por medio de las tarjetas, revisa lo que ya tenemos, pero que no sea muy complicado ni sea muy confuso.

### L2 — Correcciones y autorización (verbatim)

-lo de los saldos y deuda se calculan con los movimentos+saldo inicial, no se editan a mano", seria bueno dejar una opcion para modificacion a mano
-el stack de .net y lo demas.
-no extender de finanzas-personales-sv, sera un proyecto aparte de este, asi que igual crea las carpetas fuera de este, que sea propio "control-finanzas-fer"
-Luego lo de los reportes, metas,etc.
-Agregar una opcion de ahorro, solo con entrada y salida sencilla.

por lo demas me parece todo bien
, genera el el spec y creemos la fase 1 para la aplicacion completa.

### L3 — Decisiones de análisis

- Revisión completada: `Calendario de pagos.html` (hardcodeado, KPI desalineado 550 vs 575) y `finanzas-personales-sv` (15 rutas, 22 tablas, tarjeta duplicada cuenta+deuda, sin registro de ingreso/pago en tarjeta). No se toca nada de la app anterior ni el HTML original.
- Decisión: ajuste manual = movimiento `adjustment` por diferencia contra el saldo objetivo (deja rastro, saldos siguen derivados).
- Decisión: ahorro = cuenta única `savings` con entradas/salidas vía transferencias desde/hacia `cash`/`bank`; no afecta presupuesto.
- Decisión: Fase 1 incluye pantalla Calendario (puerto del HTML con datos actuales y tarjetas desde cuentas); reglas en BD quedan Fase 2.
