import TreeCanvas from '../renderers/TreeCanvas.jsx'
import { parseNumbers } from './arrayTopic.js'

const ORDERS = [
  { value: 'preorder', label: 'Pre-order' },
  { value: 'inorder', label: 'In-order' },
  { value: 'postorder', label: 'Post-order' },
  { value: 'levelorder', label: 'Level-order' },
]

/** Binary tree traversals (server key dsa.trees.traversal). The tree is a BST built from the values. */
export default {
  key: 'dsa.trees.traversal',
  Canvas: TreeCanvas,
  legend: [
    { label: 'Current node', swatch: 'active' },
    { label: 'On the stack / in the queue', swatch: 'path' },
    { label: 'Visiting', swatch: 'new' },
    { label: 'Visited', swatch: 'done' },
  ],
  counters: (step) => [
    { label: 'Visited', value: step.counters.visited },
    { label: step.state.auxLabel === 'Queue' ? 'Queue' : 'Stack depth', value: step.state.aux.length },
  ],
  ai: { suggestions: ['When would I use each order?', 'Why does in-order give sorted values?', 'Quiz me'] },
  input: {
    label: 'Values',
    extra: { label: 'Order', options: ORDERS, toText: (input) => input.order ?? 'inorder' },
    toText: (input) => input.values.join(', '),
    fromText: (text, order) => {
      const r = parseNumbers(text)
      if (r.error) return r
      return { input: { values: r.nums, order: order || 'inorder' } }
    },
    presets: [
      { label: 'Balanced', make: () => ({ values: [50, 30, 70, 20, 40, 60, 80], order: 'inorder' }) },
      { label: 'Lopsided', make: () => ({ values: [40, 20, 60, 10, 30, 25, 35], order: 'preorder' }) },
    ],
  },
}
