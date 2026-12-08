import { searchTopic } from './arrayTopic.js'

const sortedRandom = () => {
  const set = new Set()
  while (set.size < 12) set.add(1 + Math.floor(Math.random() * 98))
  return [...set].sort((a, b) => a - b)
}

/** Binary Search (server key dsa.searching.binary). The list must be sorted. */
export default searchTopic({
  key: 'dsa.searching.binary',
  sorted: true,
  legend: [
    { label: 'Still in range', swatch: 'idle' },
    { label: 'Middle', swatch: 'compare' },
    { label: 'Ruled out', swatch: 'out' },
    { label: 'Found', swatch: 'found' },
  ],
  counters: (step) => [
    { label: 'Target', value: step.state.key },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Left', value: step.state.range ? (step.state.range.length ? step.state.range[1] - step.state.range[0] + 1 : 0) : step.state.array.length },
  ],
  suggestions: ['Why must the list be sorted?', 'Why is it O(log n)?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => { const array = sortedRandom(); return { array, target: array[Math.floor(Math.random() * array.length)] } } },
    { label: 'Not in list', make: () => ({ array: [2, 5, 8, 12, 16, 23, 38, 56, 72, 91], target: 40 }) },
    { label: 'Last item', make: () => ({ array: [2, 5, 8, 12, 16, 23, 38, 56, 72, 91], target: 91 }) },
  ],
})
