import { useCallback, useEffect, useState } from 'react'

export type LoadState<T> =
  | { status: 'loading' }
  | { status: 'error'; error: Error }
  | { status: 'ok'; data: T }

/**
 * Runs a GET once when the component mounts and exposes the result as loading, error or ok.
 * reload() fetches again. Three read-only pages don't need a caching library.
 *
 * Pass a stable function (one defined outside the component, such as api.listRules); a new
 * arrow function on every render would fetch on every render.
 */
export function useApi<T>(load: () => Promise<T>): [LoadState<T>, () => void] {
  const [state, setState] = useState<LoadState<T>>({ status: 'loading' })
  const [version, setVersion] = useState(0)

  useEffect(() => {
    // Ignore a response that arrives after the page was left or reloaded.
    let current = true
    load().then(
      (data) => current && setState({ status: 'ok', data }),
      (error: unknown) =>
        current && setState({ status: 'error', error: error instanceof Error ? error : new Error(String(error)) }),
    )
    return () => {
      current = false
    }
  }, [load, version])

  const reload = useCallback(() => {
    setState({ status: 'loading' })
    setVersion((v) => v + 1)
  }, [])

  return [state, reload]
}
