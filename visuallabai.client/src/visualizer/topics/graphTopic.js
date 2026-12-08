/**
 * Graph input as text: "A-B, A-C, B-D" (two-way) or "A->B, B->C" (one-way). Start is a single letter.
 * Becomes { edges: [["A","B"], ...], directed, start }.
 */
export const graphInput = (presets) => ({
  label: 'Edges',
  extra: { label: 'Start', inputMode: 'text', toText: (input) => input.start ?? '' },
  toText: (input) => input.edges.map(([a, b]) => `${a}${input.directed ? '->' : '-'}${b}`).join(', '),
  fromText: (text, startText) => {
    const parts = String(text).split(/[,;\n]+/).map((p) => p.trim()).filter(Boolean)
    if (parts.length === 0) return { error: 'Enter some edges, e.g. A-B, A-C, B-D.' }
    const edges = []
    let arrows = 0
    for (const part of parts) {
      const m = part.toUpperCase().match(/^([A-Z])\s*(->|→|-|–)\s*([A-Z])$/)
      if (!m) return { error: `“${part}” isn't an edge. Write two letters joined by - (two-way) or -> (one-way).` }
      if (m[2] === '->' || m[2] === '→') arrows++
      edges.push([m[1], m[3]])
    }
    if (arrows > 0 && arrows < edges.length) return { error: 'Use - for every edge (two-way) or -> for every edge (one-way), not both.' }
    const start = String(startText).trim().toUpperCase()
    if (!/^[A-Z]$/.test(start)) return { error: 'Start must be one node letter, e.g. A.' }
    return { input: { edges, directed: arrows > 0, start } }
  },
  presets,
})

const pairs = (text) => text.split(' ').map((e) => e.split(''))

export const graphPresets = [
  { label: 'Sample', make: () => ({ edges: pairs('AB AC BD CE BC DF EF'), directed: false, start: 'A' }) },
  { label: 'Tree-like', make: () => ({ edges: pairs('AB AC BD BE CF CG'), directed: false, start: 'A' }) },
  { label: 'One-way', make: () => ({ edges: pairs('AB BC CA BD DE EB'), directed: true, start: 'A' }) },
]

export const graphLegend = (frontier) => [
  { label: 'Current', swatch: 'active' },
  { label: frontier, swatch: 'path' },
  { label: 'Finished', swatch: 'done' },
  { label: 'Edge used', swatch: 'tree-edge' },
]
