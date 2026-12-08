import { randomArray, sortingTopic } from './arrayTopic.js'

/** Merge Sort (server key dsa.sorting.merge). */
export default sortingTopic({
  key: 'dsa.sorting.merge',
  legend: [
    { label: 'Waiting', swatch: 'idle' },
    { label: 'Writing', swatch: 'swap' },
    { label: 'Merged so far', swatch: 'written' },
    { label: 'Outside this merge', swatch: 'out' },
    { label: 'Sorted', swatch: 'sorted' },
  ],
  counters: (step) => [
    { label: 'Depth', value: step.state.depth },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Writes', value: step.counters.writes },
  ],
  suggestions: ['Why is it O(n log n)?', 'Why does it need extra memory?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => ({ array: randomArray(6, 8) }) },
    { label: 'Reversed', make: () => ({ array: [8, 7, 6, 5, 4, 3, 2, 1] }) },
    { label: 'Duplicates', make: () => ({ array: [4, 2, 4, 1, 2, 4] }) },
  ],
})
