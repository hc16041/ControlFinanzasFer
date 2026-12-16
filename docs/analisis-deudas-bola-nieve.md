# Análisis de deudas y método bola de nieve

**Fecha:** 2026-12-16 · **Módulo:** Deudas (`/deudas`) · **Moneda:** USD (El Salvador)

> Documento informativo y de diseño del cálculo. No sustituye el estado de cuenta, el contrato ni asesoría legal. Las tasas anuales y saldos de deudas que no existen en la app deben confirmarse y registrarse en el módulo **Deudas**.

## 1. Foto actual de las deudas (producción)

### 1.1 Tarjetas de crédito (ruleteo, fuera de la bola de nieve)

| Orden por saldo | Tarjeta | Deuda actual | Límite | Disponible | Corte | Pago | Tasa anual |
|---:|---|---:|---:|---:|---:|---:|---|
| 1 | Niu | 1.097,98 US$ | 1.125,00 US$ | 27,02 US$ | 22 | 16 | Pendiente de configurar |
| 2 | UNO | 1.382,37 US$ | 1.400,00 US$ | 17,63 US$ | 19 | 13 | Pendiente de configurar |
| 3 | Agrícola Gold | 1.506,20 US$ | 2.000,00 US$ | 493,80 US$ | 9 | 3 | Pendiente de configurar |
| 4 | BAC | 1.537,66 US$ | 2.000,00 US$ | 462,34 US$ | 3 | 25 | Pendiente de configurar |
| 5 | EMMA Credicomer | 1.816,63 US$ | 2.000,00 US$ | 183,37 US$ | 20 | 16 | Pendiente de configurar |
| 6 | One | 2.990,48 US$ | 3.625,00 US$ | 634,52 US$ | 11 | 6 | Pendiente de configurar |
| 7 | Agrícola Platinum | 3.283,65 US$ | 3.300,00 US$ | 16,35 US$ | 9 | 3 | Pendiente de configurar |
| | **Total** | **13.614,97 US$** | **15.450,00 US$** | **1.835,03 US$** | | | |

Las tarjetas se manejan con **ruleteo** (mover dinero de unas tarjetas para pagar otras), por eso **no entran** en el orden ni en la proyección de bola de nieve; su control de saldo, límite, disponible, corte y pago está en la pantalla **Tarjetas**.

### 1.2 Cuotas de deuda del calendario (sin saldo de capital en la app)

| Cuota | Pago mensual | Día | Tipo probable | Tasa / saldo |
|---|---:|---:|---|---|
| Banco Agrícola | 240,00 US$ | 30 | Deuda normal | Pendiente de registrar |
| BAC Préstamo | 171,00 US$ | 3 | Deuda normal | Pendiente de registrar |
| BAC Extra | 153,30 US$ | 3 | Extrafinanciamiento | Pendiente de registrar |
| Cuscatlán Extra 1 | 57,67 US$ | 19 | Extrafinanciamiento | Pendiente de registrar |
| Cuscatlán Extra 2 | 25,90 US$ | 19 | Extrafinanciamiento | Pendiente de registrar |
| **Total mensual** | **647,87 US$** | | | |

Estas cinco cuotas no tienen aún saldo de capital, tasa anual ni plazo restante en la base; por eso no se pueden ordenar con precisión en la bola de nieve hasta registrarlas en **Deudas → Nueva deuda**. El módulo permite crearlas con su tasa, saldo y cuota; mientras la tasa esté vacía se calcula al 0% y se marca **Tasa pendiente**.

### 1.3 Lectura inicial

- La **bola de nieve aplica solo a deudas normales y extrafinanciamientos** (las 5 cuotas del calendario y las que registres). Las tarjetas quedan separadas para **ruleteo**.
- Las tasas exactas de cada tarjeta/producto deben tomarse del contrato o estado de cuenta (varían por banco, producto y perfil; la Ley Contra la Usura fija topes máximos que publica el BCR cada semestre). No se asume una tasa para evitar proyecciones falsas.
- Como referencia de costo anual simple, si el saldo total de tarjetas (13.614,97 US$) se mantuviera un año: al 24% serían ~3.267,59 US$ de intereses; al 36%, ~4.901,39 US$; al 48%, ~6.535,19 US$. Es solo sensibilidad, no una proyección de pago.

## 2. Método bola de nieve (deudas normales y extrafinanciamientos)

> Las tarjetas de crédito no participan en este orden porque se manejan con ruleteo.

1. Ordenar las deudas activas (tipo normal y extrafinanciamiento) de **menor a mayor saldo total** (capital + interés acumulado).
2. Pagar el mínimo/cuota de todas cada mes.
3. Todo pago extra mensual se dirige a la deuda **#1** hasta liquidarla.
4. Al liquidar la #1, su cuota mínima se suma al pago extra y se dirige a la #2; así sucesivamente.
5. En la app, el análisis muestra el orden, cuántos meses tomaría con y sin pago extra y el interés proyectado.

## 3. Recálculo según legislación salvadoreña

### 3.1 Base legal

- **Ley del Sistema de Tarjetas de Crédito (D.L. 181/2009)**
  - **Art. 17:** los intereses se calculan solo sobre el saldo de capital adeudado; no son capitalizables ni se calculan sobre comisiones o recargos.
  - **Art. 18:** el cómputo inicia desde la fecha de la compra/retiro; los intereses se calculan solo sobre capital; **todo pago se imputa en la prelación: intereses, comisiones y recargos; el remanente a capital**; literal **d)** el extrafinanciamiento se rige por condiciones de préstamo personal y **su cuota se paga separada de las operaciones normales de la tarjeta**.
  - **Art. 19:** no se cobran intereses si la totalidad de las compras del ciclo se paga antes de la fecha de pago siguiente.
  - **Art. 20:** la mora se calcula solo sobre el capital de la cuota vencida; no se puede cobrar interés moratorio y recargo a la vez; el recargo no supera el 5% del pago mínimo.
  - **Art. 22:** el cómputo se hace con **interés simple sobre saldos diarios de capital**, base **año calendario** (365/366), contando los **días efectivamente transcurridos**.
- **Ley de Protección al Consumidor, art. 12:** en créditos por cuotas o al vencimiento, los intereses se calculan sobre **saldos diarios pendientes**, base año calendario; no se cobran intereses sobre intereses devengados no pagados ni sobre comisiones/recargos; la mora se calcula sobre capital vencido y no sobre el saldo total, con tope del 5% anual sobre el capital vencido.
- **Ley Contra la Usura, art. 13-B:** no hay penalidad ni comisión por pago anticipado; el deudor puede abonar antes el monto acordado o más para reducir capital.
- **Superintendencia del Sistema Financiero:** confirma que refinanciamiento, extrafinanciamiento, compra de cartera o consolidación se pagan por separado (Ley de Tarjetas, art. 18 lit. d).

Fuentes consultadas:
- Ley del Sistema de Tarjetas de Crédito: https://www.ssf.gob.sv/wp-content/uploads/2022/02/Ley-del-Sistema-de-Tarjetas-de-Credito.pdf y texto en https://el-salvador.justia.com/nacionales/leyes/ley-del-sistema-de-tarjetas-de-credito/gdoc/
- Ley de Protección al Consumidor art. 12: https://lexossv.com/leyes/ley-de-proteccion-al-consumidor/articulo-12
- Ley Contra la Usura (reformas): https://ssf.gob.sv/descargas/Leyes/LEY-USURA-REFORMAS-FEBRERO22.pdf
- SSF, cuotas de extrafinanciamiento separadas: https://ssf.gob.sv/preguntas-frecuentes/si-tengo-refinanciamiento-extrafinanciamiento-compra-de-cartera-o-consolidacion-las-cuotas-se-pagan-por-separado/

### 3.2 Fórmula aplicada

```text
interés = capital × (tasa anual % / 100) ÷ días del año calendario (365 o 366) × días transcurridos
```

- Si el período cruza un año bisiesto o un cambio de año, el cálculo se divide por tramos de año calendario.
- **No hay capitalización:** el interés acumulado se guarda aparte y no genera interés; los pagos se imputan primero a ese interés acumulado y luego a capital.
- No se modelan comisiones/recargos por defecto (se asumen 0); los recargos por mora quedan fuera de esta estimación.
- El pago adicional se recalcula cronológicamente desde la **fecha del saldo/corte** hasta la **fecha del pago** y luego hasta hoy. Los pagos pueden estar entre la fecha del saldo y hoy; se rechaza un pago mayor al saldo adeudado a esa fecha.

### 3.3 Deuda normal vs. extrafinanciamiento

- **Deuda normal** (préstamo, crédito de cuota fija o saldo normal de tarjeta): se controla con saldo de capital, tasa anual, pago mensual y día de pago.
- **Tarjeta de crédito**: igual cálculo de interés simple diario y prelación legal; el pago mensual puede ser el mínimo o el pago planeado.
- **Extrafinanciamiento**: se registra como deuda **separada** de la tarjeta con su propia tasa, saldo, cuota y día de pago, porque legalmente su cuota se paga aparte de las operaciones normales. Un pago adicional a ese extrafinanciamiento no se mezcla con el saldo revolvente de la tarjeta.

### 3.4 Ejemplo de recálculo (prueba automatizada del módulo)

Deuda de 1.000,00 US$ al 36,5% anual con fecha de saldo 1/11/2026:
- Al 1/12/2026 (30 días): interés = 1.000 × 0,365 ÷ 365 × 30 = **30,00 US$**.
- Pago adicional de 130,00 US$ el 1/12/2026: 30,00 a intereses y 100,00 a capital; capital queda en 900,00 US$.
- Al 15/12/2026 (14 días): interés = 900 × 0,365 ÷ 365 × 14 = **12,60 US$**; saldo total **912,60 US$**.
- Si se elimina el pago, el sistema recalcula todo: interés por 44 días = 44,00 US$ y saldo 1.044,00 US$.

## 4. Módulo de control incluido

- **Análisis bola de nieve:** solo deudas normales y extrafinanciamientos, orden por saldo total ascendente, simulador de pago extra mensual, meses estimados, fecha de liquidación e intereses proyectados vs. sin extra.
- **Tus deudas:** alta/edición/archivo, tasa anual editable, saldo base con fecha de corte, cuota, día de pago, capital, interés acumulado y saldo total.
- **Tarjetas (ruleteo):** sección separada con las tarjetas importadas (saldo, día de pago; tasa y cuota pendientes) sin incluirlas en la bola de nieve; su control diario sigue en **Tarjetas**.
- **Pago adicional:** alta, edición y eliminación con recálculo y desglose (interés aplicado, capital aplicado, saldo resultante). Si la regla del calendario está vinculada a una deuda, el pago del calendario también se registra en la deuda (badge «Calendario», solo lectura en Deudas; se edita/elimina desde Movimientos).
- **Ajustar saldo:** permite fijar capital e interés acumulado reales del banco a una fecha, guardando el antes/después y recalculando los pagos posteriores; el ajuste se puede eliminar.
- **Extrafinanciamiento:** tipo de deuda independiente para mantener el control separado.

> Las tasas y saldos de las 5 cuotas del calendario y las tasas de las 7 tarjetas deben completarse en el módulo; al hacerlo, el análisis y las proyecciones se actualizan automáticamente.
