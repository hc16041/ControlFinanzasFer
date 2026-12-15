# Auditoría visual — antes y después del rediseño sobrio

**Fecha:** 2026-12-15 · **App:** `control-finanzas-fer/frontend` · **Rama:** `feat/rediseno-sober-ui`
**Método:** Playwright (MCP) en local con el mismo dataset de muestra de la auditoría base; `1440×900` escritorio y `390×844` móvil. Capturas base en `.audit-screenshots/` y posteriores en `.audit-screenshots/after/` (incluye `live-*` del despliegue y `09-movimientos-dark-desktop.png` del tema oscuro).

## 1. Resultado global

| Verificación | Antes | Después |
|---|---|---|
| Overflow horizontal (todas las rutas, 390 px) | 0 px | 0 px |
| Degradados decorativos | 1 (Ahorro) | 0 |
| Texto < 12 px (Calendario) | 42 elementos | 0 |
| Botones < 36 px | 40 / 14 / 2 / 12 / 65 / 3 / 58 | 0 en todas las rutas |
| Pestaña activa visible en nav móvil | se cortaba en Ahorro/Calendario/Reportes/Configuración | visible en todas |
| Selector de mes (`month-nav`) | flechas apiladas verticalmente | fila horizontal en desktop y móvil |
| Acento visual | rosa + menta + celeste + ámbar | un acento petróleo (`#2f5560`) + semánticos apagados |
| Contraste WCAG (nuevos tokens) | tema claro fallaba en rosa/menta/celeste (3.4–4.38) | claro 4.94–8.11 · oscuro 6.94–8.93 |
| Tests / build | backend 14/14, frontend 8/8, build OK | backend 14/14, frontend 8/8, build OK, lint exit 0 |

### Alturas de página (px)

| Pantalla | Escritorio antes → después | Móvil antes → después |
|---|---|---|
| Movimientos | 2259 → 2120 | 3739 → 3252 |
| Presupuesto | 1467 → 1333 | 1930 → 1611 |
| Tarjetas | 1175 → 1022 | 2455 → 1029 |
| Ahorro | 944 → 1025 | 1418 → 1351 |
| Calendario | 2782 → 1479 | 4672 → 2311 |
| Reportes | 1848 → 1761 | 2097 → 3601* |
| Configuración | 1857 → 1859 | 2838 → 2812 |

\* Reportes móvil crece a propósito: las tablas pasan a bloques de datos de 2 columnas para mostrar todas las columnas (antes “Variación” quedaba oculta en scroll horizontal).

### Cobertura de `tabular-nums` en importes (`US$`)

| Pantalla | Antes | Después |
|---|---|---|
| Movimientos | 22/23 | 22/23 (único faltante: label “Monto (US$)“) |
| Presupuesto | 3/16 | 15/16 (único faltante: label “Monto mensual (US$)”) |
| Tarjetas | 11/19 | 19/19 |
| Ahorro | 6/8 | 8/8 |
| Calendario | 0/62 | 62/62 |
| Reportes | 75/75 | 75/75 |
| Configuración | 0/11 | 11/11 |

## 2. Verificación por pantalla

### Movimientos — capturas `02-movimientos-*`
- Selector de mes corregido; formulario de captura compacto (en móvil Monto+Fecha y Categoría+Cuenta en dos columnas, con Nota y CTA debajo); primer viewport muestra totales y el inicio de la lista.
- Resumen en franja editorial (sin 3 tarjetas); filtros silenciosos; movimientos en ledger con líneas finas y acciones discretas.
- 0 botones < 36 px; 0 texto < 12 px; sin degradados; overflow 0.
- **Residual:** los inputs nativos de fecha/mes siguen mostrando formato del navegador (`12/15/2026`, `December 2026`) en este entorno; no se tocó lógica de captura.

### Tarjetas — capturas `04-tarjetas-*`
- Pasó de grid de 7 tiles repetidos a **master-detail**: índice compacto (horizontal scroll en móvil) + estado de cuenta.
- Foco en ciclo de facturación: deuda actual, utilización del límite con barra, límite, disponible, próximo corte y próximo pago; acciones en fila en la cabecera del detalle.
- Móvil baja de 2455 a 1029 px; importes 19/19 tabulares; botones chicos 0.
- **Tradeoff:** en móvil el índice de tarjetas es una fila horizontal con scroll (la tarjeta siguiente asoma parcialmente para indicar desplazamiento).

### Calendario — capturas `06-calendario-*`
- Eventos con fondo neutro y señal semántica apagada (borde/inset por tipo, corte con borde punteado); pills a 12 px con hasta 2 líneas; KPIs en franja con divisores; totales tabulares (62/62).
- Reglas recurrentes pasan a `<details>` cerrado por defecto (“Mostrar/Ocultar”), reduciendo el scroll móvil de 4672 a 2311 px y el de escritorio de 2782 a 1479 px.
- 0 texto < 12 px y 0 botones < 36 px; sin degradados.
- **Residual:** nombres muy largos pueden quedar en 2 líneas truncadas; conservan `title` con el nombre completo.

### Presupuesto — capturas `03-presupuesto-*`
- Filas tipo ledger sin tarjetas anidadas; barra fina y estado (excedido/cerca) con semántica apagada; alerta como línea tipográfica.
- Alta/edición en formulario compacto (en móvil campos y botón a ancho completo); resumen de 3 columnas equilibrado en móvil (sin “Disponible” huérfano).
- Importes 15/16 tabulares; alturas 1930 → 1611 px en móvil; botones chicos 0.

### Ahorro — capturas `05-ahorro-*`
- Eliminado el degradado y el saldo menta gigante; hero editorial con borde de acento, cifra principal en tinta y acciones a la derecha/al inicio en móvil.
- Movimientos en ledger; metas como filas con progreso lineal y acciones agrupadas; importes 8/8 tabulares; 0 botones < 36 px.
- **Residual:** las metas mantienen sus 5 acciones por fila (se envuelven en móvil).

### Configuración — capturas `08-configuracion-*`
- Filas administrativas tipo ledger con líneas finas; metadatos numéricos 11/11 tabulares; acciones con botones de 38 px (0 bajo 36 px).
- Se conserva toda la funcionalidad de cuentas, tarjetas, categorías y ajuste de saldo.

### Reportes — capturas `07-reportes-*`
- Resumen en franja de 4 métricas; tablas editoriales con encabezados suaves; variaciones con semántica apagada; 75/75 importes tabulares; CSV y evolución intactos.
- En móvil las tablas se reorganizan como bloques de 2 columnas por fila con etiquetas, sin ocultar “Variación” ni scroll horizontal interno.
- **Tradeoff:** la página móvil es más larga (2097 → 3601 px) a cambio de no esconder columnas.

### Login — capturas `01-login-*`
- Tarjeta centrada sobre papel cálido, tipografía serif editorial, botón de acento sobrio; sin cambios de flujo.

## 3. Sistema visual aplicado

- **Tema por defecto:** claro cálido (`--bg: #f6f3ed`, `--surface: #fffdf9`, tinta `#1e2421`, borde `#dcd5c8`); oscuro en grafito (`#141715`, `#1b1f1c`) con clase `:root.dark` y toggle persistente en `cf-theme`.
- **Un solo acento:** petróleo `#2f5560` (oscuro `#8fb3b8`) para CTA primaria, foco, enlaces y selección.
- **Semánticos apagados solo para estado:** ingreso `#3f6a55`, gasto `#944d45`, alerta `#8a6a30`, corte `#4d6076` (equivalentes oscuros incluidos).
- **Tipografía:** Source Serif 4 para títulos/display + IBM Plex Sans para UI y cifras; `.num` y `font-variant-numeric: tabular-nums` en importes, fechas y porcentajes.
- **Radios:** jerarquía 6 px controles / 10–14 px paneles; sin sombras decorativas (solo modal); sin colores hardcodeados fuera de tokens (salvo overlays/sombra).

## 4. Seguridad funcional y despliegue

- **Pruebas:** `dotnet test backend/ControlFinanzas.sln` → 14/14; `npm test` → 4 archivos / 8 tests; `npm run build` OK; `npm run lint` exit 0 (solo warnings preexistentes de React purity/effects).
- **Smoke Playwright:** selección de tarjeta BAC (utilización 34 %, 3 acciones en fila), apertura de reglas del calendario (16 filas), navegación de mes en Presupuesto, modal de edición en Movimientos: OK.
- **Redespliegue:** imagen `control-finanzas-fer:local` reconstruida; contenedor `control-finanzas-fer` recreado en `infra_proxy-net` conservando datos, `.env` y claves DataProtection; estado `healthy`.
- **Verificación en vivo:** `https://control-finanzas.ferthl.duckdns.org` → `200`, `/health/ready` → ready, assets nuevos `index-CgEftU_P.css` / `index-B2JR4Xjx.js` con tokens `#f6f3ed`, Source Serif 4 e IBM Plex Sans; login `200`; capturas `live-login-*` y `live-movimientos-*` en `.audit-screenshots/after/`.
- Los demás contenedores del VPS (`api_personales`, `calendario`, `nginx-proxy-manager`, `code-server`) siguen arriba sin cambios.
