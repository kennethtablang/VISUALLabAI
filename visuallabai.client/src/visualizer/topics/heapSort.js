import HeapCanvas from '../renderers/HeapCanvas.jsx'
import { randomArray, sortingTopic } from './arrayTopic.js'

/** Heap Sort (server key dsa.sorting.heap). */
export default {
  ...sortingTopic({
    key: 'dsa.sorting.heap',
    legend: [
      { label: 'Unsorted', swatch: 'idle' },
      { label: 'Comparing', swatch: 'compare' },
      { label: 'Swapping', swatch: 'swap' },
      { label: 'Root (largest)', swatch: 'new' },
      { label: 'In final place', swatch: 'sorted' },
    ],
    counters: (step) => [
      { label: 'Heap size', value: step.variables.heapSize ?? '–' },
      { label: 'Comparisons', value: step.counters.comparisons },
      { label: 'Swaps', value: step.counters.swaps },
    ],
    suggestions: ['Why build the heap bottom-up?', 'Heap sort vs. quick sort?', 'Quiz me'],
    presets: [
      { label: 'Random', make: () => ({ array: randomArray(7, 9) }) },
      { label: 'Already sorted', make: () => ({ array: [1, 2, 3, 4, 5, 6, 7] }) },
      { label: 'Reversed', make: () => ({ array: [7, 6, 5, 4, 3, 2, 1] }) },
    ],
  }),
  Canvas: HeapCanvas,
}
