import { randomArray, sortingTopic } from './arrayTopic.js'

/** Quick Sort, Lomuto partition (server key dsa.sorting.quick). */
export default sortingTopic({
  key: 'dsa.sorting.quick',
  legend: [
    { label: 'Unsorted', swatch: 'idle' },
    { label: 'Comparing', swatch: 'compare' },
    { label: 'Pivot', swatch: 'min' },
    { label: 'Swapping', swatch: 'swap' },
    { label: 'Outside this range', swatch: 'out' },
    { label: 'In final place', swatch: 'sorted' },
  ],
  counters: (step) => [
    { label: 'Pivot', value: step.variables.pivot ?? '–' },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Swaps', value: step.counters.swaps },
  ],
  suggestions: ['Why is the worst case O(n²)?', 'How does the pivot choice matter?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => ({ array: randomArray(6, 8) }) },
    { label: 'Already sorted', make: () => ({ array: [1, 2, 3, 4, 5, 6, 7] }) },
    { label: 'Reversed', make: () => ({ array: [7, 6, 5, 4, 3, 2, 1] }) },
  ],
})
