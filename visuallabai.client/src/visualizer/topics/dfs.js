import GraphCanvas from '../renderers/GraphCanvas.jsx'
import { graphInput, graphLegend, graphPresets } from './graphTopic.js'

/** Depth-first search (server key dsa.graphs.dfs). */
export default {
  key: 'dsa.graphs.dfs',
  Canvas: GraphCanvas,
  legend: graphLegend('On the call stack'),
  counters: (step) => [
    { label: 'Visited', value: step.counters.visited },
    { label: 'Edges checked', value: step.counters.edgesChecked },
    { label: 'Stack depth', value: step.state.aux.length },
  ],
  ai: { suggestions: ['Why use recursion here?', 'What can DFS detect?', 'Quiz me'] },
  input: graphInput(graphPresets),
}
