import MemoryCanvas from '../renderers/MemoryCanvas.jsx'
import { listField, numberField, opsCodec } from './opsTopic.js'

const codec = opsCodec({
  get: { index: true, aliases: ['read'] },
  set: { value: true, index: true, aliases: ['write', 'put'] },
  insert: { value: true, index: true, aliases: ['add'] },
  removeAt: { index: true, aliases: ['remove', 'delete', 'del'] },
})
const initial = listField('Start with', 'initial')
const capacity = numberField('Capacity', 'capacity')

/** Arrays & memory layout (server key dsa.foundations.array). */
export default {
  key: 'dsa.foundations.array',
  Canvas: MemoryCanvas,
  legend: [
    { label: 'Reading', swatch: 'active' },
    { label: 'Written', swatch: 'new' },
    { label: 'Moving', swatch: 'shift' },
    { label: 'Unused slot', swatch: 'unused' },
  ],
  counters: (step) => [
    { label: 'Length', value: step.counters.length },
    { label: 'Direct accesses', value: step.counters.accesses },
    { label: 'Moves', value: step.counters.moves },
  ],
  ai: { suggestions: ['Why is get(i) O(1)?', 'Why is insert O(n)?', 'Quiz me'] },
  input: {
    label: 'Operations',
    extras: [initial, capacity],
    toText: (input) => codec.toText(input.ops),
    fromText: (text, initialText, capacityText) => {
      const ops = codec.fromText(text)
      if (ops.error) return ops
      const start = initial.parse(initialText)
      if (start.error) return start
      const cap = capacity.parse(capacityText)
      if (cap.error) return cap
      return { input: { capacity: cap.value, initial: start.value, ops: ops.ops } }
    },
    presets: [
      { label: 'Access', make: () => ({ capacity: 8, initial: [12, 5, 8, 3, 21], ops: [
        { op: 'get', index: 3 }, { op: 'set', value: 9, index: 0 }, { op: 'get', index: 7 }] }) },
      { label: 'Insert & remove', make: () => ({ capacity: 8, initial: [12, 5, 8, 3], ops: [
        { op: 'insert', value: 7, index: 1 }, { op: 'removeAt', index: 0 }, { op: 'insert', value: 4, index: 4 }] }) },
      { label: 'Full', make: () => ({ capacity: 4, initial: [1, 2, 3, 4], ops: [{ op: 'insert', value: 5, index: 2 }] }) },
    ],
  },
}
