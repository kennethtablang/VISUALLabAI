import TreeCanvas from '../renderers/TreeCanvas.jsx'
import { listField, opsCodec, opsInput } from './opsTopic.js'

const codec = opsCodec({
  insert: { value: true, aliases: ['add', 'put'] },
  search: { value: true, aliases: ['find', 'contains', 'get'] },
  delete: { value: true, aliases: ['remove', 'del'] },
})

/** Binary search tree (server key dsa.trees.bst). */
export default {
  key: 'dsa.trees.bst',
  Canvas: TreeCanvas,
  legend: [
    { label: 'cur', swatch: 'active' },
    { label: 'Path taken', swatch: 'path' },
    { label: 'Found / new', swatch: 'new' },
    { label: 'Successor', swatch: 'succ' },
    { label: 'Being deleted', swatch: 'removing' },
  ],
  counters: (step) => [
    { label: 'Nodes', value: step.counters.nodes },
    { label: 'Height', value: step.counters.height },
    { label: 'Comparisons', value: step.counters.comparisons },
  ],
  ai: { suggestions: ['Why is search O(log n) here?', 'When does a BST get slow?', 'Quiz me'] },
  input: opsInput({
    codec,
    extra: listField('Start with', 'initial'),
    extraKey: 'initial',
    presets: [
      { label: 'Insert & search', make: () => ({ initial: [50, 30, 70, 20, 40, 80], ops: [
        { op: 'insert', value: 60 }, { op: 'insert', value: 35 }, { op: 'search', value: 60 }, { op: 'search', value: 45 }] }) },
      { label: 'Delete cases', make: () => ({ initial: [50, 30, 70, 20, 40, 60, 80, 65], ops: [
        { op: 'delete', value: 20 }, { op: 'delete', value: 30 }, { op: 'delete', value: 50 }] }) },
      { label: 'Build from empty', make: () => ({ initial: [], ops: [45, 20, 70, 10, 30, 60].map((value) => ({ op: 'insert', value })) }) },
    ],
  }),
}
