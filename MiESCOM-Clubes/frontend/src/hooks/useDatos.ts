import { useCallback, useEffect, useState } from 'react'
import { errorMessage } from '../api/http'

/**
 * Carga los datos de una página al abrirla. "cargar" debe ser una función fija (definida fuera
 * del componente). Si una recarga falla, se conservan los datos anteriores y se muestra el error.
 */
export function useDatos<T>(cargar: (signal: AbortSignal) => Promise<T>) {
  const [datos, setDatos] = useState<T>()
  const [error, setError] = useState<string>()
  const [cargando, setCargando] = useState(true)
  const [intento, setIntento] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    cargar(controller.signal)
      .then((nuevos) => {
        setDatos(nuevos)
        setError(undefined)
        setCargando(false)
      })
      .catch((cause) => {
        if (!controller.signal.aborted) {
          setError(errorMessage(cause))
          setCargando(false)
        }
      })
    return () => controller.abort()
  }, [cargar, intento])

  const recargar = useCallback(() => {
    setCargando(true)
    setIntento((n) => n + 1)
  }, [])

  return { datos, setDatos, error, cargando, recargar }
}
