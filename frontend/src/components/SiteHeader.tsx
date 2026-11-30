import type { ReactNode } from 'react'
import escomLogo from '../assets/logos/escom.png'
import ipnLogo from '../assets/logos/ipn-lema.png'

type SiteHeaderProps = {
  /** A la derecha de la franja blanca; por ejemplo, el nombre del alumno. */
  bandEnd?: ReactNode
  /** Al inicio de la barra azul, a la izquierda; por ejemplo, el botón del menú en pantallas chicas. */
  barStart?: ReactNode
  /** Ocupa todo el ancho (con menú lateral) en lugar de centrarse. */
  wide?: boolean
}

/**
 * Encabezado con el estilo de escom.ipn.mx, sin elementos del Gobierno de México:
 * franja blanca con el logo del IPN y barra azul con el escudo de ESCOM en una pestaña blanca.
 * Al desplazarse, la franja blanca se oculta y la barra azul queda fija arriba.
 * Logos originales en resources/ (fuera del repo).
 */
export function SiteHeader({ bandEnd, barStart, wide = false }: SiteHeaderProps) {
  const inner = `site-header__inner${wide ? ' site-header__inner--wide' : ''}`

  return (
    <header className="site-header">
      <div className="site-header__band">
        <div className={inner}>
          <img
            className="site-header__ipn"
            src={ipnLogo}
            width={370}
            height={112}
            alt="Instituto Politécnico Nacional. La Técnica al Servicio de la Patria"
          />
          {bandEnd}
        </div>
      </div>
      <div className="site-header__bar">
        <div className={inner}>
          {barStart}
          <span className="escom-tab">
            <img src={escomLogo} width={149} height={104} alt="Escuela Superior de Cómputo" />
          </span>
          <p className="site-header__title">MiESCOM</p>
        </div>
      </div>
    </header>
  )
}
