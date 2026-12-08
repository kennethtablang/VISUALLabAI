import { useCallback, useEffect, useState } from 'react'

export const SPEEDS = [0.25, 0.5, 1, 2, 4] // FR-VIS-03
const BASE_INTERVAL_MS = 900

/**
 * Playback engine (FR-VIS-02/03/04): step index, play/pause, speed and scrubbing over `total` steps.
 * Steps carry full snapshots, so jumping to any index (including backward) is exact (FR-VIS-05).
 */
export function usePlayback(total, initialIndex = 0) {
  const [rawIndex, setRawIndex] = useState(initialIndex)
  const [playing, setPlaying] = useState(false)
  const [speed, setSpeed] = useState(1)

  const lastIndex = Math.max(0, total - 1)
  const index = Math.max(0, Math.min(rawIndex, lastIndex))

  useEffect(() => {
    if (!playing) return
    const t = setTimeout(() => {
      const next = Math.min(index + 1, lastIndex)
      setRawIndex(next)
      if (next >= lastIndex) setPlaying(false)
    }, Math.round(BASE_INTERVAL_MS / speed))
    return () => clearTimeout(t)
  }, [playing, index, lastIndex, speed])

  const goTo = useCallback((n) => {
    setPlaying(false)
    setRawIndex(Math.max(0, Math.min(n, lastIndex)))
  }, [lastIndex])

  /** Jump without clamping to the current total; used right after a new sequence loads. Stable identity. */
  const jump = useCallback((n) => {
    setPlaying(false)
    setRawIndex(Math.max(0, n))
  }, [])

  const toggle = useCallback(() => {
    if (playing) { setPlaying(false); return }
    if (lastIndex === 0) return
    if (index >= lastIndex) setRawIndex(0)
    setPlaying(true)
  }, [playing, index, lastIndex])

  const shiftSpeed = useCallback((dir) => {
    setSpeed((s) => {
      const i = SPEEDS.indexOf(s)
      return SPEEDS[Math.max(0, Math.min(SPEEDS.length - 1, (i < 0 ? 2 : i) + dir))]
    })
  }, [])

  return {
    index, total, lastIndex, playing, speed, setSpeed, goTo, jump, toggle,
    first: () => goTo(0),
    prev: () => goTo(index - 1),
    next: () => goTo(index + 1),
    last: () => goTo(lastIndex),
    faster: () => shiftSpeed(1),
    slower: () => shiftSpeed(-1),
  }
}
