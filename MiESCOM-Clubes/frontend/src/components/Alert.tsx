export type Notice = {
  tone: 'error' | 'info' | 'success'
  message: string
}

export function Alert({ notice }: { notice: Notice }) {
  const className = notice.tone === 'error' ? 'alert' : `alert alert--${notice.tone}`
  const role = notice.tone === 'error' ? 'alert' : 'status'

  return (
    <p className={className} role={role}>
      {notice.message}
    </p>
  )
}
