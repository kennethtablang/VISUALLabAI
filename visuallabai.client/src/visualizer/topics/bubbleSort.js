import BarArrayCanvas from '../renderers/BarArrayCanvas.jsx'

const randomArray = () => {
  const n = 6 + Math.floor(Math.random() * 3)
  return Array.from({ length: n }, () => 1 + Math.floor(Math.random() * 20))
}

/** Bubble Sort (server key dsa.sorting.bubble). Validation limits live on the server. */
export default {
  key: 'dsa.sorting.bubble',
  Canvas: BarArrayCanvas,
  legend: [
    { label: 'Unsorted', swatch: 'idle' },
    { label: 'Comparing', swatch: 'compare' },
    { label: 'Swapping', swatch: 'swap' },
    { label: 'Sorted', swatch: 'sorted' },
  ],
  counters: (step) => [
    { label: 'Pass', value: step.state.pass },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Swaps', value: step.counters.swaps },
  ],
  // Suggested questions in the AI Tutor (design: "What’s the worst case?", "Is it stable?", "Quiz me").
  ai: { suggestions: ['What’s the worst case?', 'Is it stable?', 'Quiz me'] },
  input: {
    label: 'Input',
    toText: (input) => input.array.join(', '),
    fromText: (text) => {
      const parts = String(text).split(/[\s,]+/).filter(Boolean)
      const nums = parts.map(Number)
      if (parts.length === 0 || nums.some((x) => !Number.isFinite(x)))
        return { error: 'Use numbers only, separated by commas.' }
      return { input: { array: nums } }
    },
    presets: [
      { label: 'Random', make: () => ({ array: randomArray() }) },
      { label: 'Reversed', make: () => ({ array: [9, 8, 7, 6, 5, 4, 3, 2] }) },
      { label: 'Nearly sorted', make: () => ({ array: [1, 2, 4, 3, 5, 7, 6, 8] }) },
    ],
  },
}
