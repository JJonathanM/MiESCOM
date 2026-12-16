import { useCallback, useState, type FormEvent } from 'react'
import type { Actividad, Horario } from '../api/actividades'
import { agregarHorario, getHorarios, quitarHorario, type NuevoHorario } from '../api/asistencia'
import { errorMessage } from '../api/http'
import { Alert, type Notice } from '../components/Alert'
import { ConfirmButton } from '../components/ConfirmButton'
import { PorActividad } from '../components/PorActividad'
import { Toast } from '../components/Toast'
import { useDatos } from '../hooks/useDatos'
import { DIAS, formatHoras } from '../utils/fecha'

/** Horario semanal de la actividad; de aquí salen las sesiones para pasar lista. */
export function HorarioPage() {
  return (
    <PorActividad title="Horario" text="Los alumnos lo ven en el catálogo y con él se arma el pase de lista.">
      {(actividad) => <HorarioActividad actividad={actividad} />}
    </PorActividad>
  )
}

function HorarioActividad({ actividad }: { actividad: Actividad }) {
  const cargar = useCallback((signal: AbortSignal) => getHorarios(actividad.id, signal), [actividad.id])
  const { datos, setDatos, error, cargando } = useDatos(cargar)
  const [notice, setNotice] = useState<Notice>()
  // Cambia al guardar, para vaciar el formulario.
  const [formulario, setFormulario] = useState(0)
  const [ocupado, setOcupado] = useState(false)

  async function ejecutar(accion: () => Promise<string>) {
    setOcupado(true)
    setNotice(undefined)
    try {
      setNotice({ tone: 'success', message: await accion() })
    } catch (cause) {
      setNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setOcupado(false)
    }
  }

  const agregar = (nuevo: NuevoHorario) =>
    ejecutar(async () => {
      setDatos(await agregarHorario(nuevo))
      setFormulario((n) => n + 1)
      return nuevo.dias.length === 1 ? 'Agregaste el horario.' : `Agregaste el horario en ${nuevo.dias.length} días.`
    })

  const quitar = (horario: Horario) =>
    ejecutar(async () => {
      await quitarHorario(horario.id)
      setDatos((prev) => prev && { ...prev, horarios: prev.horarios.filter((h) => h.id !== horario.id) })
      return `Quitaste el horario del ${DIAS[horario.dia - 1].toLowerCase()}. Las listas guardadas se conservan.`
    })

  if (error) {
    return <Alert notice={{ tone: 'error', message: error }} />
  }
  if (!datos) {
    return cargando ? <p className="muted">Cargando horario…</p> : null
  }
  if (!datos.periodo) {
    return <Alert notice={{ tone: 'info', message: 'La administración todavía no registra el semestre.' }} />
  }

  return (
    <>
      <section className="card">
        <h2>Horario del semestre {datos.periodo}</h2>
        {datos.horarios.length === 0 ? (
          <p className="muted">Todavía no hay horario. Agrégalo abajo.</p>
        ) : (
          <ul className="rows">
            {datos.horarios.map((horario) => (
              <HorarioRow key={horario.id} horario={horario} ocupado={ocupado} onQuitar={() => void quitar(horario)} />
            ))}
          </ul>
        )}
      </section>

      <HorarioForm
        key={formulario}
        actividad={actividad}
        ocupado={ocupado}
        onSubmit={(nuevo) => void agregar(nuevo)}
        onError={(message) => setNotice({ tone: 'error', message })}
      />

      <Toast notice={notice} onClose={() => setNotice(undefined)} />
    </>
  )
}

type HorarioRowProps = { horario: Horario; ocupado: boolean; onQuitar: () => void }

function HorarioRow({ horario, ocupado, onQuitar }: HorarioRowProps) {
  const dia = DIAS[horario.dia - 1]
  return (
    <li className="row">
      <div>
        <p>
          <strong>{dia}</strong> · {formatHoras(horario.horaInicio, horario.horaFin)}
        </p>
        <p className="muted">
          {horario.lugar}
          {horario.modalidadNombre && ` · ${horario.modalidadNombre}`}
        </p>
      </div>
      <ConfirmButton
        label="Quitar"
        confirmLabel="Sí, quitar"
        ariaLabel={`Quitar el horario del ${dia.toLowerCase()}`}
        ocupado={ocupado}
        onConfirm={onQuitar}
      />
    </li>
  )
}

type HorarioFormProps = {
  actividad: Actividad
  ocupado: boolean
  onSubmit: (nuevo: NuevoHorario) => void
  onError: (message: string) => void
}

function HorarioForm({ actividad, ocupado, onSubmit, onError }: HorarioFormProps) {
  const [dias, setDias] = useState<number[]>([])
  const [horaInicio, setHoraInicio] = useState('')
  const [horaFin, setHoraFin] = useState('')
  const [lugar, setLugar] = useState('')
  const [modalidadId, setModalidadId] = useState('')

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (dias.length === 0) {
      onError('Elige al menos un día.')
      return
    }
    if (horaFin <= horaInicio) {
      onError('La hora de término debe ser después de la de inicio.')
      return
    }
    onSubmit({
      actividadId: actividad.id,
      modalidadId: modalidadId ? Number(modalidadId) : null,
      dias,
      horaInicio,
      horaFin,
      lugar: lugar.trim(),
    })
  }

  return (
    <form className="card form" onSubmit={handleSubmit}>
      <div className="card__header">
        <h2>Agregar horario</h2>
        <p className="muted">Elige todos los días que tengan la misma hora y lugar.</p>
      </div>

      <fieldset className="day-picker">
        <legend>Días</legend>
        {DIAS.map((nombre, i) => (
          <label key={nombre} className="modality-option">
            <input
              className="sr-only"
              type="checkbox"
              checked={dias.includes(i + 1)}
              onChange={(event) =>
                setDias((prev) => (event.target.checked ? [...prev, i + 1] : prev.filter((d) => d !== i + 1)))
              }
            />
            {nombre}
          </label>
        ))}
      </fieldset>

      <div className="form-grid">
        <div className="field">
          <label htmlFor="hora-inicio">Empieza</label>
          <input
            id="hora-inicio"
            type="time"
            required
            value={horaInicio}
            onChange={(event) => setHoraInicio(event.target.value)}
          />
        </div>
        <div className="field">
          <label htmlFor="hora-fin">Termina</label>
          <input
            id="hora-fin"
            type="time"
            required
            value={horaFin}
            onChange={(event) => setHoraFin(event.target.value)}
          />
        </div>
        <div className="field">
          <label htmlFor="horario-lugar">Lugar</label>
          <input
            id="horario-lugar"
            required
            maxLength={200}
            placeholder="Cancha, edificio o salón"
            value={lugar}
            onChange={(event) => setLugar(event.target.value)}
          />
        </div>
        {actividad.modalidades.length > 0 && (
          <div className="field">
            <label htmlFor="horario-modalidad">Para</label>
            <select
              id="horario-modalidad"
              value={modalidadId}
              onChange={(event) => setModalidadId(event.target.value)}
            >
              <option value="">Todas las modalidades</option>
              {actividad.modalidades.map((modalidad) => (
                <option key={modalidad.id} value={modalidad.id}>
                  {modalidad.nombre}
                </option>
              ))}
            </select>
          </div>
        )}
      </div>

      <div className="card__actions">
        <button className="button button--primary" type="submit" disabled={ocupado}>
          {ocupado ? 'Guardando…' : 'Agregar horario'}
        </button>
      </div>
    </form>
  )
}
