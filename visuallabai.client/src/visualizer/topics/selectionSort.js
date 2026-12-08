import { randomArray, sortingTopic } from './arrayTopic.js'

/** Selection Sort (server key dsa.sorting.selection). */
export default sortingTopic({
  key: 'dsa.sorting.selection',
  legend: [
    { label: 'Unsorted', swatch: 'idle' },
    { label: 'Comparing', swatch: 'compare' },
    { label: 'Smallest so far', swatch: 'min' },
    { label: 'Swapping', swatch: 'swap' },
    { label: 'Sorted', swatch: 'sorted' },
  ],
  counters: (step) => [
    { label: 'Pass', value: step.state.pass },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Swaps', value: step.counters.swaps },
  ],
  suggestions: ['Why is it not stable?', 'How many swaps at most?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => ({ array: randomArray() }) },
    { label: 'Reversed', make: () => ({ array: [9, 8, 7, 6, 5, 4, 3, 2] }) },
    { label: 'Already sorted', make: () => ({ array: [1, 2, 3, 4, 5, 6] }) },
  ],
})
