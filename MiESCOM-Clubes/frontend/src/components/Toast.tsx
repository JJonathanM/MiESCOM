import type { Notice } from './Alert'

type ToastProps = {
  notice: Notice | undefined
  onClose: () => void
}

/** Resultado de una acción, fijo abajo en la pantalla: se ve aunque la lista sea larga. */
export function Toast({ notice, onClose }: ToastProps) {
  return (
    <div role="status">
      {notice && (
        <div className={`toast toast--${notice.tone}`}>
          <p>{notice.message}</p>
          <button className="button button--secondary button--small" type="button" onClick={onClose}>
            Cerrar
          </button>
        </div>
      )}
    </div>
  )
}
