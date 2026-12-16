type PageHeaderProps = {
  title: string
  text: string
  cargando: boolean
  onRecargar: () => void
}

/** Título de una página con datos y botón para volver a consultarlos. */
export function PageHeader({ title, text, cargando, onRecargar }: PageHeaderProps) {
  return (
    <div className="toolbar">
      <title>{`${title} · MiESCOM Actividades`}</title>
      <div className="page__header">
        <h1>{title}</h1>
        <p className="muted">{text}</p>
      </div>
      <button className="button button--secondary button--small" type="button" onClick={onRecargar} disabled={cargando}>
        {cargando ? 'Actualizando…' : 'Actualizar'}
      </button>
    </div>
  )
}
