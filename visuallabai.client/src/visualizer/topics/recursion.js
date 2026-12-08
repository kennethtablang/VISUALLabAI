import RecursionCanvas from '../renderers/RecursionCanvas.jsx'

const FUNCTIONS = [
  { value: 'factorial', label: 'Factorial' },
  { value: 'fibonacci', label: 'Fibonacci' },
  { value: 'hanoi', label: 'Towers of Hanoi' },
]

/** Recursion & the call stack (server key dsa.foundations.recursion). */
export default {
  key: 'dsa.foundations.recursion',
  Canvas: RecursionCanvas,
  legend: [
    { label: 'Running', swatch: 'active' },
    { label: 'Waiting on the stack', swatch: 'waiting' },
    { label: 'Returned', swatch: 'done' },
  ],
  counters: (step) => [
    { label: 'Calls', value: step.counters.calls },
    { label: 'Depth', value: step.counters.depth },
    { label: step.state.function === 'hanoi' ? 'Moves' : 'Max depth', value: step.state.function === 'hanoi' ? step.counters.moves : step.counters.maxDepth },
  ],
  ai: { suggestions: ['What is a base case?', 'Why can recursion overflow the stack?', 'Quiz me'] },
  input: {
    label: 'n',
    extras: [{ label: 'Function', options: FUNCTIONS, toText: (input) => input.function ?? 'factorial' }],
    toText: (input) => String(input.n),
    fromText: (text, fn = 'factorial') => {
      const v = Number(String(text).trim())
      if (String(text).trim() === '' || !Number.isInteger(v)) return { error: 'Enter a whole number for n.' }
      return { input: { function: fn, n: v } }
    },
    presets: [
      { label: 'factorial(5)', make: () => ({ function: 'factorial', n: 5 }) },
      { label: 'fib(5)', make: () => ({ function: 'fibonacci', n: 5 }) },
      { label: 'Hanoi, 3 discs', make: () => ({ function: 'hanoi', n: 3 }) },
    ],
  },
}
