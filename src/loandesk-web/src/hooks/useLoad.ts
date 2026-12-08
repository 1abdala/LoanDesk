import { useCallback, useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'

export interface LoadState<T> {
  data: T | null
  error: ApiError | null
  loading: boolean
  /** Load again, e.g. after a change was saved. */
  reload: () => void
}

interface Result<T> {
  requestId: string
  data: T | null
  error: ApiError | null
}

/**
 * Loads data when the component appears, whenever `key` changes and on reload().
 * A request that is no longer needed (the user moved on) is cancelled, so an old answer
 * never overwrites a newer one. "Loading" is derived: the latest request has no result yet.
 */
export function useLoad<T>(load: (signal: AbortSignal) => Promise<T>, key: string): LoadState<T> {
  // The latest load function, without restarting the request on every render.
  const loadRef = useRef(load)
  useEffect(() => {
    loadRef.current = load
  })

  const [version, setVersion] = useState(0)
  const requestId = `${key}#${version}`
  const [result, setResult] = useState<Result<T> | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    loadRef.current(controller.signal).then(
      (data) => setResult({ requestId, data, error: null }),
      (e: unknown) => {
        if (controller.signal.aborted) return
        const error = e instanceof ApiError ? e : new ApiError(0, 'Could not reach the server. Please try again.')
        setResult({ requestId, data: null, error })
      },
    )
    return () => controller.abort()
  }, [requestId])

  const reload = useCallback(() => setVersion((v) => v + 1), [])

  const loading = result?.requestId !== requestId
  // While reloading the same item, keep showing the previous data instead of a blank page.
  const sameItem = result?.requestId.startsWith(`${key}#`) ?? false
  return {
    data: sameItem ? (result?.data ?? null) : null,
    error: loading ? null : (result?.error ?? null),
    loading,
    reload,
  }
}
