import CellsCanvas from '../renderers/CellsCanvas.jsx'
import { numberField, opsCodec, opsInput } from './opsTopic.js'

const codec = opsCodec({ push: { value: true, aliases: ['add'] }, pop: { aliases: ['remove'] }, peek: { aliases: ['top'] } })
const randomOps = () => {
  const ops = []
  for (let i = 0; i < 7; i++) {
    ops.push(Math.random() < 0.6 ? { op: 'push', value: 1 + Math.floor(Math.random() * 20) } : { op: Math.random() < 0.7 ? 'pop' : 'peek' })
  }
  return ops
}

/** Stack on an array (server key dsa.linear.stack). */
export default {
  key: 'dsa.linear.stack',
  Canvas: CellsCanvas,
  legend: [
    { label: 'Empty slot', swatch: 'empty' },
    { label: 'Reading', swatch: 'active' },
    { label: 'Just pushed', swatch: 'new' },
    { label: 'Overflow / underflow', swatch: 'error' },
  ],
  counters: (step) => [
    { label: 'Size', value: step.counters.size },
    { label: 'Pushes', value: step.counters.pushes },
    { label: 'Pops', value: step.counters.pops },
  ],
  ai: { suggestions: ['Why is it called LIFO?', 'Where are stacks used?', 'Quiz me'] },
  input: opsInput({
    codec,
    extra: numberField('Capacity', 'capacity'),
    extraKey: 'capacity',
    presets: [
      { label: 'Random', make: () => ({ capacity: 5, ops: randomOps() }) },
      { label: 'Overflow', make: () => ({ capacity: 3, ops: [1, 2, 3, 4].map((v) => ({ op: 'push', value: v })) }) },
      { label: 'Underflow', make: () => ({ capacity: 3, ops: [{ op: 'push', value: 8 }, { op: 'pop' }, { op: 'pop' }] }) },
    ],
  }),
}
