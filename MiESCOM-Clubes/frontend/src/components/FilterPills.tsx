type FilterPillsProps<T extends string> = {
  label: string
  options: { id: T; label: string; total: number }[]
  value: T
  onChange: (value: T) => void
}

/** Botones para filtrar una lista, cada uno con su total. */
export function FilterPills<T extends string>({ label, options, value, onChange }: FilterPillsProps<T>) {
  return (
    <div className="filter-pills" role="group" aria-label={label}>
      {options.map((option) => (
        <button
          key={option.id}
          className="filter-pill"
          type="button"
          aria-pressed={value === option.id}
          onClick={() => onChange(option.id)}
        >
          {option.label} ({option.total})
        </button>
      ))}
    </div>
  )
}
