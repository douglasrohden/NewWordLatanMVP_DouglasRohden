import { useEffect, useState } from 'react'
import { api, errorMessage } from './api.ts'

// Loads `path` from the API, and loads it again when the path changes or when reload() is called.
// While a new answer is on its way, the previous data stays on screen.
export function useApi<T>(path: string) {
  const [data, setData] = useState<T>()
  const [error, setError] = useState<string>()
  const [reloads, setReloads] = useState(0)

  useEffect(() => {
    let outdated = false

    api
      .get<T>(path)
      .then((result) => {
        if (outdated) return
        setData(result)
        setError(undefined)
      })
      .catch((problem: unknown) => {
        if (!outdated) setError(errorMessage(problem))
      })

    // A newer request has started (or the page was closed): this answer must be ignored.
    return () => {
      outdated = true
    }
  }, [path, reloads])

  return { data, error, reload: () => setReloads((count) => count + 1) }
}
