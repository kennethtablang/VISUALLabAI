import binarySearch from '../topics/binarySearch.js'
import arrayMemory from '../topics/arrayMemory.js'
import bfs from '../topics/bfs.js'
import bst from '../topics/bst.js'
import bubbleSort from '../topics/bubbleSort.js'
import dfs from '../topics/dfs.js'
import doublyList from '../topics/doublyList.js'
import heapSort from '../topics/heapSort.js'
import insertionSort from '../topics/insertionSort.js'
import linearSearch from '../topics/linearSearch.js'
import linkedList from '../topics/linkedList.js'
import mergeSort from '../topics/mergeSort.js'
import queue from '../topics/queue.js'
import quickSort from '../topics/quickSort.js'
import recursion from '../topics/recursion.js'
import selectionSort from '../topics/selectionSort.js'
import stack from '../topics/stack.js'
import traversal from '../topics/traversal.js'

/**
 * Client half of the plug-in contract (SRS §9.4, NFR-MNT-01): one module per visualizer key.
 * A module provides { key, Canvas, legend, counters(step), input: { label, toText, fromText, presets } }.
 * `Canvas` is a React component that receives ({ step, prevStep }) and animates the transition.
 */
const modules = [bubbleSort, selectionSort, insertionSort, mergeSort, quickSort, heapSort, linearSearch, binarySearch,
  stack, queue, linkedList, doublyList, bst, traversal, bfs, dfs, arrayMemory, recursion]

const byKey = new Map(modules.map((m) => [m.key.toLowerCase(), m]))

export const getRendererModule = (key) => byKey.get(String(key).toLowerCase()) ?? null
