/** Marca a quien no tiene registro del semestre en MiESCOM. No muestra nada si está inscrito o no se sabe. */
export function NoInscritoBadge({ inscrito }: { inscrito: boolean | null }) {
  return inscrito === false ? <span className="badge badge--rojo">No inscrito en el semestre</span> : null
}
