import { useState, type FormEvent } from 'react'
import type { Cita, Solicitud } from '../api/solicitudes'
import { toDateTimeLocal } from '../utils/fecha'

type CitaFormProps = {
  solicitud: Solicitud
  enviando: boolean
  onSubmit: (cita: Cita) => void
  onCancel: () => void
}

/** Formulario para citar a un aspirante. Si ya tenía cita, empieza con esos datos. */
export function CitaForm({ solicitud, enviando, onSubmit, onCancel }: CitaFormProps) {
  const [fechaHora, setFechaHora] = useState(
    solicitud.citaFechaHora ? toDateTimeLocal(new Date(solicitud.citaFechaHora)) : '',
  )
  const [lugar, setLugar] = useState(solicitud.citaLugar ?? '')
  const [mensaje, setMensaje] = useState(solicitud.citaMensaje ?? '')
  // Los mismos límites que revisa el servidor: de ahora a un año.
  const [limites] = useState(() => {
    const unAnio = new Date()
    unAnio.setFullYear(unAnio.getFullYear() + 1)
    return { min: toDateTimeLocal(new Date()), max: toDateTimeLocal(unAnio) }
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    onSubmit({ fechaHora: new Date(fechaHora).toISOString(), lugar: lugar.trim(), mensaje: mensaje.trim() })
  }

  return (
    <form className="cita-form" onSubmit={handleSubmit}>
      <div className="cita-form__grid">
        <div className="field">
          <label htmlFor="cita-fecha">Fecha y hora</label>
          <input
            id="cita-fecha"
            type="datetime-local"
            min={limites.min}
            max={limites.max}
            required
            autoFocus
            value={fechaHora}
            onChange={(event) => setFechaHora(event.target.value)}
          />
        </div>
        <div className="field">
          <label htmlFor="cita-lugar">Lugar</label>
          <input
            id="cita-lugar"
            required
            maxLength={200}
            placeholder="Edificio y salón"
            value={lugar}
            onChange={(event) => setLugar(event.target.value)}
          />
        </div>
      </div>
      <div className="field">
        <label htmlFor="cita-mensaje">Mensaje (opcional)</label>
        <input
          id="cita-mensaje"
          maxLength={500}
          placeholder="Qué debe llevar o saber el aspirante"
          value={mensaje}
          onChange={(event) => setMensaje(event.target.value)}
        />
      </div>
      <div className="card__actions">
        <button className="button button--primary button--small" type="submit" disabled={enviando}>
          {enviando ? 'Enviando…' : 'Guardar cita'}
        </button>
        <button className="button button--secondary button--small" type="button" disabled={enviando} onClick={onCancel}>
          Cancelar
        </button>
      </div>
    </form>
  )
}
