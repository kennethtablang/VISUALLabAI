import { randomArray, sortingTopic } from './arrayTopic.js'

/** Insertion Sort (server key dsa.sorting.insertion). */
export default sortingTopic({
  key: 'dsa.sorting.insertion',
  legend: [
    { label: 'Not yet placed', swatch: 'idle' },
    { label: 'Comparing', swatch: 'compare' },
    { label: 'Shifting', swatch: 'swap' },
    { label: 'Key’s free slot', swatch: 'hole' },
    { label: 'In order so far', swatch: 'sorted' },
  ],
  counters: (step) => [
    { label: 'Key', value: step.state.key ?? '–' },
    { label: 'Comparisons', value: step.counters.comparisons },
    { label: 'Shifts', value: step.counters.shifts },
  ],
  suggestions: ['Why is it fast on nearly sorted lists?', 'Is it stable?', 'Quiz me'],
  presets: [
    { label: 'Random', make: () => ({ array: randomArray() }) },
    { label: 'Nearly sorted', make: () => ({ array: [1, 2, 4, 3, 5, 7, 6, 8] }) },
    { label: 'Reversed', make: () => ({ array: [8, 7, 6, 5, 4, 3, 2, 1] }) },
  ],
})
