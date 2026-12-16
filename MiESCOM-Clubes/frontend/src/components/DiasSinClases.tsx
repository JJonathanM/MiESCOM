import { useState, type FormEvent } from 'react'
import { errorMessage } from '../api/http'
import { agregarDiaSinClases, quitarDiaSinClases, type DiaSinClases } from '../api/periodos'
import { formatFecha } from '../utils/fecha'
import type { Notice } from './Alert'
import { ConfirmButton } from './ConfirmButton'

type DiasSinClasesProps = {
  dias: DiaSinClases[]
  onNotice: (notice: Notice | undefined) => void
  onCambio: () => void
}

/** Vacaciones y días festivos: esos días no se pasa lista ni se cuentan faltas. */
export function DiasSinClases({ dias, onNotice, onCambio }: DiasSinClasesProps) {
  const [desde, setDesde] = useState('')
  const [hasta, setHasta] = useState('')
  const [motivo, setMotivo] = useState('')
  const [ocupado, setOcupado] = useState(false)

  async function ejecutar(accion: () => Promise<string>) {
    setOcupado(true)
    onNotice(undefined)
    try {
      onNotice({ tone: 'success', message: await accion() })
      onCambio()
    } catch (cause) {
      onNotice({ tone: 'error', message: errorMessage(cause) })
    } finally {
      setOcupado(false)
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void ejecutar(async () => {
      const guardado = await agregarDiaSinClases({ desde, hasta: hasta || null, motivo: motivo.trim() })
      setDesde('')
      setHasta('')
      setMotivo('')
      return `Agregaste «${guardado.motivo}».`
    })
  }

  return (
    <section className="card">
      <div className="card__header">
        <h2>Días sin clases</h2>
        <p className="muted">
          Vacaciones, días festivos y suspensiones. Esos días no se pasa lista ni se cuentan faltas en ninguna actividad.
        </p>
      </div>

      {dias.length > 0 && (
        <ul className="rows">
          {dias.map((dia) => (
            <li key={dia.id} className="row">
              <div>
                <p>
                  <strong>{dia.motivo}</strong>
                </p>
                <p className="muted">
                  {formatFecha(dia.desde)}
                  {dia.hasta !== dia.desde && ` a ${formatFecha(dia.hasta)}`}
                </p>
              </div>
              {dia.puedeQuitarse && (
                <ConfirmButton
                  label="Quitar"
                  confirmLabel="Sí, quitar"
                  ariaLabel={`Quitar ${dia.motivo}`}
                  ocupado={ocupado}
                  onConfirm={() =>
                    void ejecutar(async () => {
                      await quitarDiaSinClases(dia.id)
                      return `Quitaste «${dia.motivo}».`
                    })
                  }
                />
              )}
            </li>
          ))}
        </ul>
      )}

      <form className="form" onSubmit={handleSubmit}>
        <div className="form-grid">
          <div className="field">
            <label htmlFor="sin-clases-desde">Primer día</label>
            <input
              id="sin-clases-desde"
              type="date"
              required
              value={desde}
              onChange={(event) => setDesde(event.target.value)}
            />
          </div>
          <div className="field">
            <label htmlFor="sin-clases-hasta">Último día (si son varios)</label>
            <input
              id="sin-clases-hasta"
              type="date"
              min={desde}
              value={hasta}
              onChange={(event) => setHasta(event.target.value)}
            />
          </div>
          <div className="field">
            <label htmlFor="sin-clases-motivo">Motivo</label>
            <input
              id="sin-clases-motivo"
              required
              maxLength={100}
              placeholder="Vacaciones"
              value={motivo}
              onChange={(event) => setMotivo(event.target.value)}
            />
          </div>
        </div>
        <div className="card__actions">
          <button className="button button--primary" type="submit" disabled={ocupado}>
            {ocupado ? 'Guardando…' : 'Agregar'}
          </button>
        </div>
      </form>
    </section>
  )
}
