import CellsCanvas from '../renderers/CellsCanvas.jsx'
import { numberField, opsCodec, opsInput } from './opsTopic.js'

const codec = opsCodec({
  enqueue: { value: true, aliases: ['add', 'offer', 'enq', 'push'] },
  dequeue: { aliases: ['remove', 'poll', 'deq', 'pop'] },
  peek: { aliases: ['front'] },
})

/** Circular queue on an array (server key dsa.linear.queue). */
export default {
  key: 'dsa.linear.queue',
  Canvas: CellsCanvas,
  legend: [
    { label: 'Empty slot', swatch: 'empty' },
    { label: 'Reading / target slot', swatch: 'active' },
    { label: 'Just added', swatch: 'new' },
    { label: 'Overflow / underflow', swatch: 'error' },
  ],
  counters: (step) => [
    { label: 'Size', value: step.counters.size },
    { label: 'Front', value: step.state.pointers.front },
    { label: 'Rear', value: step.state.pointers.rear },
  ],
  ai: { suggestions: ['Why use a circular array?', 'How is this different from a stack?', 'Quiz me'] },
  input: opsInput({
    codec,
    extra: numberField('Capacity', 'capacity'),
    extraKey: 'capacity',
    presets: [
      { label: 'Wrap around', make: () => ({ capacity: 4, ops: [
        { op: 'enqueue', value: 3 }, { op: 'enqueue', value: 8 }, { op: 'enqueue', value: 5 }, { op: 'dequeue' }, { op: 'dequeue' },
        { op: 'enqueue', value: 9 }, { op: 'enqueue', value: 2 }, { op: 'enqueue', value: 6 }, { op: 'peek' }] }) },
      { label: 'Overflow', make: () => ({ capacity: 3, ops: [1, 2, 3, 4].map((v) => ({ op: 'enqueue', value: v })) }) },
      { label: 'Underflow', make: () => ({ capacity: 3, ops: [{ op: 'enqueue', value: 8 }, { op: 'dequeue' }, { op: 'dequeue' }] }) },
    ],
  }),
}
