# Compras — Optimizador de tarjetas (El Salvador)

Rama: `main` · Entrega: commits locales + push a `main` + redespliegue en VPS · Runners: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test`, `npm run build`, `npm run lint`.

## Specs

S1. **Navegación "Compras"**: agregar sección `/compras` con la etiqueta "Compras" en la navegación principal de escritorio y en el menú móvil, siguiendo el estilo visual y los componentes existentes.

S2. **Banner de Alertas de "Días de Oro"**: si hoy es día 20 o 25 del mes, mostrar una alerta destacada en la parte superior con las promociones activas de hoy; si no es ninguno de esos días, mostrar cuántos días faltan para el próximo día 20 o 25.
- Día 20: Emma Credicomer → Supermercados (20% de descuento); Niu de crédito → Gasolineras UNO (10% de cashback).
- Día 25: Emma Credicomer → Gasolineras Puma (25% de descuento, tope máximo $10.00; punto óptimo de carga $40.00; reportar en `credicomer.com.sv`).

S3. **Recomendador Rápido (formulario interactivo)**:
- Selector de Categoría: `Online (Amazon, Temu, AliExpress, Shein, eBay)`, `Gasolina (Gasolineras UNO)`, `Gasolina (Puma u otras)`, `Supermercado`, `Restaurantes, comida rápida y cafés`, `Servicios básicos (luz, internet, agua)`, `Electrónica cara o artículos frágiles`, `Otros comercios (General)`.
- Campo de Monto ($) de la compra.
- Checkbox opcional "¿Es pago en cargo automático?" visible solo si se selecciona Servicios Básicos.
- Selector de Fecha, por defecto la fecha de hoy, editable para planificar compras.
- Tarjeta de Resultado con: Tarjeta Recomendada (#1), porcentaje de retorno, ahorro estimado en dólares, explicación/advertencia (por ejemplo "No aplica en Niu por ser menor a $10" y "Recuerda reportar la compra en credicomer.com.sv"), y Opción de Respaldo (#2).

S4. **Lógica de recomendación desacoplada** (`cardOptimizer.ts`) con las reglas exactas en orden de prioridad:
1. Día 20:
   - Supermercado → #1 Emma Credicomer (20% de descuento), #2 BAC Economía Gold (5%).
   - Gasolina UNO → #1 Niu de crédito (10% de cashback), #2 UNO Cuscatlán (6%).
2. Día 25:
   - Gasolina Puma/Otras → Emma Credicomer (25% de descuento, tope máximo $10.00). Si el monto > $40.00, calcular el descuento máximo en $10.00 y mostrar la nota: `Punto óptimo de carga: $40.00 para maximizar el 25%. Reportar en credicomer.com.sv.`
3. Reglas por Categoría (días normales):
   - Online: si `monto >= 10` y `niuTopado == false` → Niu (5%); si `monto < 10` o `niuTopado == true` y `emmaTopado == false` → Emma (2%); si ambas topadas → One Atlántida (1.5%).
   - Gasolina UNO: #1 UNO Cuscatlán (6% descuento inmediato en POS Cuscatlán); #2 BAC Economía Gold (3%).
   - Gasolina Puma/Otras: #1 BAC Economía Gold (3%); #2 Emma (2%) o One Atlántida (1.5%).
   - Supermercado: si `bacTopado == false` → #1 BAC (5%); respaldo Emma (2%) o One (1.5%).
   - Restaurantes/Cafés: si `monto >= 10` y `niuTopado == false` → Niu (5%); si no → Emma (2%). Si `monto < 10` mostrar "No aplica en Niu por ser menor a $10".
   - Servicios Básicos: si `esCargoAutomatico == true` → BAC (3%); si no → Emma (2%).
   - Electrónica Cara/Frágil: #1 Banco Agrícola Platinum (Visa) priorizando seguros: garantía extendida (1 año extra), protección de compra (180 días) y protección de precio (30 días); #2 Niu de crédito (5%).
   - Otros Comercios: si `emmaTopado == false` → Emma (2%); si `emmaTopado == true` → One Atlántida (1.5%).

S5. **Panel de Progreso de Topes Mensuales**:
- Barras de progreso para: Niu de crédito ($0 / $35.00 de cashback acumulado, 5% en compras ≥ $10), BAC Economía Gold ($0 / $35.00 de CashBAC acumulado, 5% súper / 3% gas y servicios en cargo automático), Emma Credicomer ($0 / $20.00 de cashback acumulado, 2% general).
- Botón "Registrar esta compra" en la tarjeta de resultado para descontar automáticamente el cashback ganado del tope mensual correspondiente.
- Persistencia del acumulado de cashback por tarjeta del mes en curso, reiniciándose automáticamente el día 1 de cada mes y con botón manual "Reiniciar mes".

S6. **Catálogo / Matriz de Referencia**: tabla colapsable o pestaña secundaria con el resumen completo de las 7 tarjetas y sus reglas.

S7. **Backend y persistencia**: entidad/tabla SQLite para compras registradas, endpoints autenticados, migración EF Core, validaciones y pruebas backend.

S8. **Entrega**: código en `main`, repo `https://github.com/hc16041/ControlFinanzasFer.git` actualizado, imagen reconstruida y contenedor `control-finanzas-fer` redesplegado healthy en `https://control-finanzas.ferthl.duckdns.org`.

## Tasks

- T1 — Tests primero (RED): `card-optimizer.test.ts`, `purchases.test.tsx`, `PurchaseTests.cs`. Route: inline. Status: done (RED observado: módulo faltante y namespace `Purchases` inexistente).
- T2 — Backend: entidad `CardPurchase`, `PurchaseService`, endpoints `/api/purchases`, migración EF Core. Route: inline. Status: done (38/38 tests backend; migración `20261220010551_AddCardPurchases` verificada sobre copia de la DB de producción: 7→8 migraciones, 29 transacciones / 9 cuentas / 12 deudas intactas).
- T3 — Frontend: `cardOptimizer.ts`, página `Purchases.tsx`, estilos, ruta y navegación. Route: inline. Status: done (39/39 tests frontend, build y lint OK).
- T4 — Verificación: `dotnet test`, `npm test`, `npm run build`, `npm run lint`, prueba manual en navegador. Route: inline. Status: done (E2E local con Playwright: login, día 20 Emma 20%, registro Online Niu 5% → tope 5/35 persistente tras recarga, móvil 390px sin overflow).
- T5 — Commit, push a `main`, build de imagen y redespliegue en VPS con verificación HTTPS. Route: inline. Status: done (commits `c2d65af` API y `d3b1f4b` web; push a `main`; imagen `control-finanzas-fer:local` reconstruida con `control-finanzas-fer:local-prev` como rollback; backup de DB en `data-backup-20261220T010849Z`; contenedor healthy; HTTPS `/health/ready` 200, `/compras` 200, `/api/purchases` 401 sin sesión; DB de producción con 8 migraciones, tabla `card_purchases` y datos intactos: 29 transacciones, 9 cuentas, 12 deudas).

## Log

L1. Usuario (2026-12-19): "En el control finanzas necesito un cambio, lee estos dos .md '/config/workspace/estrategia_de_tarjetas_el_salvador.md' '/config/workspace/prompt_para_m_dulo_compras.md'"

L2. (2026-12-19) Implementación completada:
- Backend: `Domain/Entities/CardPurchase.cs`, `Application/Purchases/{PurchaseModels,CardCatalog,PurchaseService}.cs`, `Api/Endpoints/PurchasesEndpoints.cs`, `DbSet<CardPurchase>` en `AppDbContext`, registro en `Program.cs`, migración `20261220010551_AddCardPurchases`.
- Endpoints: `GET /api/purchases?month=YYYY-MM`, `POST /api/purchases`, `DELETE /api/purchases/{id}`, `POST /api/purchases/reset`. Topes agregados por mes: Niu $35, BAC $35, Emma $20; `CapAmount` solo cuenta cashback (los descuentos de Días de Oro de Emma no consumen su tope de cashback general). El backend limita el cashback al remanente del tope.
- Frontend: `src/lib/cardOptimizer.ts` (reglas exactas y catálogo de 7 tarjetas), `src/pages/Purchases.tsx`, ruta `/compras`, enlace en nav de escritorio y en Más > Planificación del móvil, estilos en `styles.css` y tipos/métodos en `api/client.ts`.
- Pruebas: `card-optimizer.test.ts` (14), `purchases.test.tsx` (3), `PurchaseTests.cs` (5); suite completa 39 frontend y 38 backend en verde. `npm run build` y `npm run lint` OK (solo warnings preexistentes).
- E2E local Playwright: banner countdown "Falta 1 día para el próximo día 20", recomendación día 20 Emma 20% / BAC 5%, registro de compra Online $100 en Niu 5%, tope Niu 5/35 persistente tras recargar, layout móvil 390px sin scroll horizontal.
- Migración probada sobre copia de la DB de producción antes de desplegar.

L3. (2026-12-19) Despliegue en producción:
- Backup de datos: `/home/ubuntu/apps/control-finanzas-fer/data-backup-20261220T010849Z`.
- Imagen nueva `control-finanzas-fer:local` (rollback: `control-finanzas-fer:local-prev`); contenedor recreado con mismas variables/montos/red `infra_proxy-net`, healthy.
- Verificación HTTPS `https://control-finanzas.ferthl.duckdns.org`: `/health/ready` 200, `/compras` 200, `/favicon.ico` 200 image/x-icon, `/api/purchases?month=2026-12` 401 sin sesión.
- DB de producción verificada (copia consistente con WAL): 8 migraciones, última `20261220010551_AddCardPurchases`, tabla `card_purchases` presente, 29 transacciones / 9 cuentas / 12 deudas intactas.
