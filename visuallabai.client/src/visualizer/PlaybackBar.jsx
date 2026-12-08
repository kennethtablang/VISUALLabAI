import { FirstGlyph, LastGlyph, NextGlyph, PauseGlyph, PlayGlyph, PrevGlyph } from '../components/Icons.jsx'
import Segmented from '../components/Segmented.jsx'

const SHOWN_SPEEDS = [0.5, 1, 2]

/** Floating glass capsule (design handoff §3.2): first · prev · play · next · last | n / N | scrubber | speed. */
export default function PlaybackBar({ pb, disabled }) {
  // Keyboard +/- can reach 0.25× and 4× (FR-VIS-03); show that speed too when it is active.
  const speeds = [...new Set([...SHOWN_SPEEDS, pb.speed])].sort((a, b) => a - b)
    .map((v) => ({ value: v, label: `${v}×` }))

  return (
    <div className="playback glass">
      <button type="button" className="pb-btn pb-edge t" onClick={pb.first} disabled={disabled} aria-label="First step"><FirstGlyph /></button>
      <button type="button" className="pb-btn t" onClick={pb.prev} disabled={disabled} aria-label="Previous step"><PrevGlyph /></button>
      <button type="button" className="pb-play t" onClick={pb.toggle} disabled={disabled} aria-label={pb.playing ? 'Pause' : 'Play'}>
        {pb.playing ? <PauseGlyph /> : <PlayGlyph />}
      </button>
      <button type="button" className="pb-btn t" onClick={pb.next} disabled={disabled} aria-label="Next step"><NextGlyph /></button>
      <button type="button" className="pb-btn pb-edge t" onClick={pb.last} disabled={disabled} aria-label="Last step"><LastGlyph /></button>
      <div className="pb-divider" aria-hidden="true" />
      <div className="pb-count" aria-label={`Step ${pb.index + 1} of ${pb.total}`}>
        {disabled ? '–' : `${pb.index + 1} / ${pb.total}`}
      </div>
      <input type="range" className="pb-range" min="0" max={pb.lastIndex} value={pb.index} disabled={disabled}
        onChange={(e) => pb.goTo(Number(e.target.value))} aria-label="Timeline"
        aria-valuetext={`Step ${pb.index + 1} of ${pb.total}`} />
      <Segmented label="Speed" size="pill" options={speeds} value={pb.speed} onChange={pb.setSpeed} />
    </div>
  )
}
