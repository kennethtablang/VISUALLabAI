import BarArrayCanvas from '../renderers/BarArrayCanvas.jsx'

/** Helpers shared by the array topics (sorting and searching). Validation limits live on the server. */
export const randomArray = (min = 6, max = 8) => {
  const n = min + Math.floor(Math.random() * (max - min + 1))
  return Array.from({ length: n }, () => 1 + Math.floor(Math.random() * 20))
}

export const parseNumbers = (text) => {
  const parts = String(text).split(/[\s,]+/).filter(Boolean)
  const nums = parts.map(Number)
  if (parts.length === 0 || nums.some((x) => !Number.isFinite(x)))
    return { error: 'Use numbers only, separated by commas.' }
  return { nums }
}

/** A sorting topic: input is just the list. */
export const sortingTopic = ({ key, legend, counters, suggestions, presets }) => ({
  key,
  Canvas: BarArrayCanvas,
  legend,
  counters,
  ai: { suggestions },
  input: {
    label: 'Input',
    toText: (input) => input.array.join(', '),
    fromText: (text) => {
      const r = parseNumbers(text)
      return r.error ? r : { input: { array: r.nums } }
    },
    presets,
  },
})

/** A searching topic: the list plus a target in a second field. */
export const searchTopic = ({ key, legend, counters, suggestions, presets, sorted = false }) => ({
  key,
  Canvas: BarArrayCanvas,
  legend,
  counters,
  ai: { suggestions },
  input: {
    label: sorted ? 'Sorted list' : 'List',
    extra: { label: 'Find', toText: (input) => String(input.target ?? '') },
    toText: (input) => input.array.join(', '),
    fromText: (text, targetText) => {
      const r = parseNumbers(text)
      if (r.error) return r
      const target = Number(String(targetText ?? '').trim())
      if (String(targetText ?? '').trim() === '' || !Number.isFinite(target))
        return { error: 'Enter the number to find.' }
      return { input: { array: r.nums, target } }
    },
    presets,
  },
})
