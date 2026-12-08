import LinkedListCanvas from '../renderers/LinkedListCanvas.jsx'
import { listField, opsCodec, opsInput } from './opsTopic.js'

const codec = opsCodec({
  addFirst: { value: true, aliases: ['prepend', 'addhead', 'pushfront'] },
  addLast: { value: true, aliases: ['append', 'add', 'addtail', 'pushback'] },
  insert: { value: true, index: true, aliases: ['insertat'] },
  remove: { value: true, aliases: ['delete', 'del'] },
  find: { value: true, aliases: ['search', 'contains'] },
})

/** Singly linked list (server key dsa.linear.linkedlist). */
export default {
  key: 'dsa.linear.linkedlist',
  Canvas: LinkedListCanvas,
  legend: [
    { label: 'Node', swatch: 'idle' },
    { label: 'cur / prev', swatch: 'active' },
    { label: 'New or found', swatch: 'new' },
    { label: 'Already passed', swatch: 'visited' },
  ],
  counters: (step) => [
    { label: 'Length', value: step.counters.length },
    { label: 'Hops', value: step.counters.hops },
  ],
  ai: { suggestions: ['Why is adding at the head O(1)?', 'Linked list vs. array?', 'Quiz me'] },
  input: opsInput({
    codec,
    extra: listField('Start with', 'initial'),
    extraKey: 'initial',
    presets: [
      { label: 'Insert & remove', make: () => ({ initial: [3, 7, 1], ops: [
        { op: 'addFirst', value: 5 }, { op: 'insert', value: 4, index: 2 }, { op: 'remove', value: 7 }] }) },
      { label: 'Find', make: () => ({ initial: [12, 4, 9, 30, 6], ops: [{ op: 'find', value: 30 }, { op: 'find', value: 2 }] }) },
      { label: 'From empty', make: () => ({ initial: [], ops: [
        { op: 'addLast', value: 2 }, { op: 'addLast', value: 4 }, { op: 'addFirst', value: 1 }, { op: 'remove', value: 4 }] }) },
    ],
  }),
}
