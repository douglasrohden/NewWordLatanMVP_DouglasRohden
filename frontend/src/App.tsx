import { useEffect, useState } from 'react'

type ApiStatus = 'checking' | 'online' | 'offline'

const statusText: Record<ApiStatus, string> = {
  checking: 'Comprobando la conexión…',
  online: 'API y base de datos en línea',
  offline: 'Sin conexión con la API o la base de datos',
}

export default function App() {
  const [status, setStatus] = useState<ApiStatus>('checking')

  useEffect(() => {
    fetch('/api/health')
      .then((response) => setStatus(response.ok ? 'online' : 'offline'))
      .catch(() => setStatus('offline'))
  }, [])

  return (
    <main>
      <h1>Horizonte</h1>
      <p>Mira tus próximos 90 días antes de que venzan los pagos.</p>
      <p role="status" className={`status ${status}`}>
        {statusText[status]}
      </p>
    </main>
  )
}
