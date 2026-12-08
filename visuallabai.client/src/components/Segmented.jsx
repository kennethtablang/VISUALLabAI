/** iOS segmented control: role=group + aria-pressed on each option (design handoff §8). */
export default function Segmented({ label, options, value, onChange, size = 'md', stretch = false, className = '' }) {
  return (
    <div role="group" aria-label={label}
      className={`segmented segmented--${size}${stretch ? ' segmented--stretch' : ''} ${className}`}>
      {options.map((o) => {
        const opt = typeof o === 'object' ? o : { value: o, label: String(o) }
        return (
          <button key={opt.value} type="button" aria-pressed={opt.value === value}
            disabled={opt.disabled} title={opt.title}
            onClick={() => onChange(opt.value)}>
            {opt.label}
          </button>
        )
      })}
    </div>
  )
}
