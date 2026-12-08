import { randomArray, searchTopic } from './arrayTopic.js'

/** Linear Search (server key dsa.searching.linear). */
export default searchTopic({
  key: 'dsa.searching.linear',
  legend: [
    { label: 'Not checked', swatch: 'idle' },
    { label: 'Checking', swatch: 'compare' },
    { label: 'Checked', swatch: 'visited' },
    { label: 'Found', swatch: 'found' },
  ],
  counters: (step) => [
    { label: 'Target', value: step.state.key },
    { label: 'Comparisons', value: step.counters.comparisons },
  ],
  suggestions: ['What is the worst case?', 'When is linear search better than binary?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => { const array = randomArray(8, 10); return { array, target: array[Math.floor(Math.random() * array.length)] } } },
    { label: 'Not in list', make: () => ({ array: [7, 3, 9, 1, 5, 8], target: 4 }) },
    { label: 'First item', make: () => ({ array: [7, 3, 9, 1, 5, 8], target: 7 }) },
  ],
})
