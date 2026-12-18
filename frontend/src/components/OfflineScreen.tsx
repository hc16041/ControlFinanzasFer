export function OfflineScreen({ onRetry }: { onRetry: () => void }) {
  return (
    <div className="login-screen">
      <div className="login-card offline-card" role="status">
        <div className="brand login-brand">
          <span className="brand-mark" aria-hidden="true">
            CF
          </span>
          Control Finanzas Fer
        </div>
        <h1>Sin conexión</h1>
        <p className="muted">
          No pudimos conectar con el servidor. Revisá tu internet; cuando vuelva la conexión,
          reintentamos automáticamente.
        </p>
        <button type="button" className="full-width" onClick={onRetry}>
          Reintentar
        </button>
      </div>
    </div>
  )
}
