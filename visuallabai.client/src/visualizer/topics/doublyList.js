import ListVariantCanvas from '../renderers/ListVariantCanvas.jsx'
import { listField, opsCodec } from './opsTopic.js'

const common = {
  addFirst: { value: true, aliases: ['prepend', 'addhead', 'pushfront'] },
  addLast: { value: true, aliases: ['append', 'add', 'addtail', 'pushback'] },
  removeFirst: { aliases: ['removehead', 'popfront', 'pollfirst'] },
  removeLast: { aliases: ['removetail', 'popback', 'polllast'] },
  remove: { value: true, aliases: ['delete', 'del'] },
  find: { value: true, aliases: ['search', 'contains'] },
}
const codecs = {
  doubly: opsCodec({ ...common, backward: { aliases: ['reverse', 'printbackward', 'backwards'] } }),
  circular: opsCodec({ ...common, traverse: { aliases: ['print', 'walk', 'visit'] } }),
}
const initial = listField('Start with', 'initial')

/** Doubly and circular linked lists (server key dsa.linear.doublylinkedlist). */
export default {
  key: 'dsa.linear.doublylinkedlist',
  Canvas: ListVariantCanvas,
  legend: [
    { label: 'cur', swatch: 'active' },
    { label: 'New or found', swatch: 'new' },
    { label: 'Being removed', swatch: 'removing-node' },
    { label: 'Already passed', swatch: 'visited' },
  ],
  counters: (step) => [
    { label: 'Length', value: step.counters.length },
    { label: 'Hops', value: step.counters.hops },
  ],
  ai: { suggestions: ['Why is removeLast O(1) here?', 'Where are circular lists used?', 'Quiz me'] },
  input: {
    label: 'Operations',
    extras: [
      initial,
      { label: 'Kind', options: [{ value: 'doubly', label: 'Doubly' }, { value: 'circular', label: 'Circular' }],
        toText: (input) => input.kind ?? 'doubly' },
    ],
    toText: (input) => (codecs[input.kind] ?? codecs.doubly).toText(input.ops),
    fromText: (text, initialText, kind = 'doubly') => {
      const ops = (codecs[kind] ?? codecs.doubly).fromText(text)
      if (ops.error) return ops
      const start = initial.parse(initialText)
      if (start.error) return start
      return { input: { kind, initial: start.value, ops: ops.ops } }
    },
    presets: [
      { label: 'Doubly: both ends', make: () => ({ kind: 'doubly', initial: [3, 7, 1], ops: [
        { op: 'addFirst', value: 5 }, { op: 'addLast', value: 9 }, { op: 'removeLast' }, { op: 'remove', value: 7 }, { op: 'backward' }] }) },
      { label: 'Circular: round trip', make: () => ({ kind: 'circular', initial: [3, 7, 1], ops: [
        { op: 'addLast', value: 4 }, { op: 'traverse' }, { op: 'find', value: 8 }, { op: 'removeLast' }] }) },
    ],
  },
}
