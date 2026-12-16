import { useState } from 'react'

type ConfirmButtonProps = {
  label: string
  /** Lo que se lee al pedir la confirmación; por ejemplo, "Sí, quitar". */
  confirmLabel: string
  /** Si "label" no basta para saber sobre qué actúa. */
  ariaLabel?: string
  ocupado: boolean
  onConfirm: () => void
}

/** Botón que pide confirmar antes de hacer algo que no se deshace fácil. */
export function ConfirmButton({ label, confirmLabel, ariaLabel, ocupado, onConfirm }: ConfirmButtonProps) {
  const [confirmando, setConfirmando] = useState(false)

  if (!confirmando) {
    return (
      <button
        className="button button--small button--secondary"
        type="button"
        aria-label={ariaLabel}
        disabled={ocupado}
        onClick={() => setConfirmando(true)}
      >
        {label}
      </button>
    )
  }
  return (
    <div className="card__actions">
      <button
        className="button button--small button--danger-outline"
        type="button"
        disabled={ocupado}
        onClick={() => {
          setConfirmando(false)
          onConfirm()
        }}
      >
        {confirmLabel}
      </button>
      <button
        className="button button--small button--secondary"
        type="button"
        autoFocus
        disabled={ocupado}
        onClick={() => setConfirmando(false)}
      >
        No
      </button>
    </div>
  )
}
