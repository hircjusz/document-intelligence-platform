export interface Chip {
  id: string;
  name: string;
  count?: number;
}

/** Category filter chips with counts (DOC-4, SRCH-5); "All" has an empty id. */
export function Chips({
  chips,
  selected,
  onSelect,
  label = 'Filter by category',
}: {
  chips: Chip[];
  selected: string;
  onSelect: (id: string) => void;
  label?: string;
}) {
  return (
    <div role="group" aria-label={label} className="flex flex-wrap gap-2">
      {chips.map((chip) => {
        const on = chip.id === selected;
        return (
          <button
            key={chip.id || 'all'}
            type="button"
            aria-pressed={on}
            onClick={() => onSelect(chip.id)}
            className={`h-9 rounded-full border px-3 text-sm ${
              on ? 'border-accent bg-accent text-white' : 'border-line-strong bg-white text-ink hover:bg-hover'
            }`}
          >
            {chip.name}
            {chip.count !== undefined && <span className="ml-1.5 font-mono text-xs opacity-80">{chip.count}</span>}
          </button>
        );
      })}
    </div>
  );
}
