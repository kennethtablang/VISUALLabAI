import GraphCanvas from '../renderers/GraphCanvas.jsx'
import { graphInput, graphLegend, graphPresets } from './graphTopic.js'

/** Breadth-first search (server key dsa.graphs.bfs). */
export default {
  key: 'dsa.graphs.bfs',
  Canvas: GraphCanvas,
  legend: graphLegend('In the queue'),
  counters: (step) => [
    { label: 'Visited', value: step.counters.visited },
    { label: 'Edges checked', value: step.counters.edgesChecked },
    { label: 'Queue', value: step.state.aux.length },
  ],
  ai: { suggestions: ['Why does BFS find shortest paths?', 'BFS vs. DFS?', 'Quiz me'] },
  input: graphInput(graphPresets),
}
