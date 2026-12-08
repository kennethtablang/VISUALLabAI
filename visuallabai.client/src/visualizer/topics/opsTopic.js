import { parseNumbers } from './arrayTopic.js'

/**
 * Helpers for operation-driven topics (stack, queue, linked list).
 * Text like "push 5, pop, insert 9 at 2" becomes [{ op: 'push', value: 5 }, { op: 'pop' }, { op: 'insert', value: 9, index: 2 }].
 *
 * @param grammar { canonicalName: { value?: true, index?: true, aliases?: [] } }
 */
export const opsCodec = (grammar) => {
  const lookup = new Map()
  for (const [name, g] of Object.entries(grammar)) {
    for (const alias of [name, ...(g.aliases ?? [])]) lookup.set(alias.toLowerCase().replace(/[^a-z]/g, ''), name)
  }
  const names = Object.keys(grammar).join(', ')

  const toText = (ops) => ops.map((o) =>
    [o.op, o.value, o.index == null ? null : o.value == null ? o.index : `at ${o.index}`].filter((x) => x != null).join(' ')).join(', ')

  const fromText = (text) => {
    const parts = String(text).split(/[,;\n]+/).map((p) => p.trim()).filter(Boolean)
    if (parts.length === 0) return { error: `Type some operations, e.g. ${Object.keys(grammar)[0]} 5.` }
    const ops = []
    for (const part of parts) {
      const words = part.split(/\s+/)
      const word = words.filter((w) => !/^-?\d+$/.test(w) && w.toLowerCase() !== 'at').join('').toLowerCase().replace(/[^a-z]/g, '')
      const op = lookup.get(word)
      if (!op) return { error: `“${part}” isn’t an operation here. Use: ${names}.` }
      const nums = (part.match(/-?\d+/g) ?? []).map(Number)
      const g = grammar[op]
      const need = (g.value ? 1 : 0) + (g.index ? 1 : 0)
      if (nums.length < need) {
        const example = g.value && g.index ? `a value and a position, e.g. ${op} 9 at 2` : g.index ? `a position, e.g. ${op} 2` : `a number, e.g. ${op} 5`
        return { error: `${op} needs ${example}.` }
      }
      const item = { op }
      if (g.value) item.value = nums[0]
      if (g.index) item.index = nums[g.value ? 1 : 0]
      ops.push(item)
    }
    return { ops }
  }

  return { toText, fromText }
}

/** Second field holding a single whole number (capacity). */
export const numberField = (label, key) => ({
  label,
  toText: (input) => String(input[key] ?? ''),
  parse: (text) => {
    const v = Number(String(text).trim())
    return String(text).trim() === '' || !Number.isInteger(v) ? { error: `Enter a whole number for ${label.toLowerCase()}.` } : { value: v }
  },
})

/** Second field holding a list of numbers (a linked list's starting values; may be empty). */
export const listField = (label, key) => ({
  label,
  wide: true,
  toText: (input) => (input[key] ?? []).join(', '),
  parse: (text) => {
    if (String(text).trim() === '') return { value: [] }
    const r = parseNumbers(text)
    return r.error ? { error: `${label}: use numbers separated by commas.` } : { value: r.nums }
  },
})

/** Builds the module's `input` block from an ops codec and a second field. */
export const opsInput = ({ codec, extra, extraKey, presets }) => ({
  label: 'Operations',
  extra,
  toText: (input) => codec.toText(input.ops),
  fromText: (text, extraText) => {
    const ops = codec.fromText(text)
    if (ops.error) return ops
    const second = extra.parse(extraText)
    if (second.error) return second
    return { input: { [extraKey]: second.value, ops: ops.ops } }
  },
  presets,
})
