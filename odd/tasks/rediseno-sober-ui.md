# Rediseño sobrio UI/UX — Control Finanzas Fer

- Objective: apply the `fintech-sober-design` audit findings across all screens of `control-finanzas-fer/frontend`, preserving API/domain logic and tests, then redeploy and produce a post-redesign visual audit compared with the baseline.
- Branch: `feat/rediseno-sober-ui` | Tests: `dotnet test backend/ControlFinanzas.sln`, `cd frontend && npm test && npm run build`
- Design contract: `/config/.config/opencode/skills/fintech-sober-design/` + baseline audit screenshots in `.audit-screenshots/`.

## Specs

- S1: Light warm-neutral editorial token system (paper/stone/graphite) with one sober petrol/slate accent, muted semantic colors only for states; dark theme adapted; no decorative gradients.
- S2: Typography: serif editorial display + sans UI; `tabular-nums` on all amounts, dates and percentages; accessible contrast in both themes.
- S3: Global shell/nav/buttons/forms/modals refined; fix `.month-nav` layout; active nav visible on mobile; touch targets >= 36px.
- S4: Movimientos priority 1: compact capture, summary strip, editorial ledger list, quiet filters.
- S5: Tarjetas priority 2: billing-cycle master/detail (compact selector, utilization, statement metrics, actions row).
- S6: Calendario priority 3: muted event styling, readable pills, tabular totals, compact KPIs, rules/upcoming hierarchy.
- S7: Presupuesto priority 4: consumption-vs-limit ledger rows, tabular rows, inline add form, balanced mobile summary.
- S8: Ahorro priority 5: remove gradient, sober statement header, goals list rows with tabular values.
- S9: Configuración priority 6: ledger-style rows, tabular metadata, grouped quiet actions.
- S10: Reportes priority 7: strip summary, muted semantics, responsive stacked tables (no hidden columns), keep CSV/evolution.
- S11: Login priority 8: editorial token alignment.
- S12: Redesign is presentational only: no API/route/domain/test contract changes; build + tests green; redeploy and capture post-audit screenshots + comparison report.

## Tasks

- T1 | S1, S2, S3 | inline | pending | Theme default/tokens, fonts, Layout nav fix, global CSS rewrite
- T2 | S4, S5, S6 | inline | pending | Movimientos, Tarjetas, Calendario markup/CSS restyle
- T3 | S7, S8, S9, S10, S11 | inline | pending | Presupuesto, Ahorro, Configuración, Reportes, Login restyle
- T4 | S12 | inline | pending | Tests/build, local after screenshots, comparison audit, redeploy, live verification

## Log

### L1 — Pedido (verbatim)

rediseña entonces, con todo lo que me indicas por cambiar, prioriza como indicas, luego de eso, necesito que redespliegues para verificar los cambios visuales, asi adicional, comparar con la auditoria de screen que hiciste, necesito que generes una nueva auditoria para verificar que ese hayan aplicado los cambios.

### L2 — Decisiones

- Se aplican primero los cambios transversales (tokens, tipografía, nav, month-nav, touch targets) y luego el orden de prioridad de la auditoría: Movimientos → Tarjetas → Calendario → Presupuesto → Ahorro → Configuración → Reportes → Login.
- Tema claro por defecto (papel cálido + tinta grafito + acento petróleo); tema oscuro en grafito cálido con la misma semántica.
- La auditoría posterior se hace localmente con el mismo dataset de muestra que la línea base; el despliegue se verifica en vivo por HTTPS.
