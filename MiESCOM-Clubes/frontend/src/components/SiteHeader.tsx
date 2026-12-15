import type { ReactNode } from 'react'
import escomLogo from '../assets/logos/escom.png'
import ipnLogo from '../assets/logos/ipn-lema.png'

type SiteHeaderProps = {
  bandEnd?: ReactNode
  wide?: boolean
}

export function SiteHeader({ bandEnd, wide = false }: SiteHeaderProps) {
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
          <span className="escom-tab">
            <img src={escomLogo} width={149} height={104} alt="Escuela Superior de Cómputo" />
          </span>
          <p className="site-header__title">MiESCOM · Gestión de Clubes</p>
        </div>
      </div>
    </header>
  )
}
