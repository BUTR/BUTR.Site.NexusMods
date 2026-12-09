import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { cn } from '@/lib/cn';
import { useDismiss } from './useDismiss';

interface SuggestionBase {
  kind: string; // badge label, e.g. Module / Game / Mod / Exception
  label: string; // mono value
  note?: string;
  /** Text written into the box when reached by arrow key; omit when the label is not query text. */
  completion?: string;
}

/**
 * An entry either applies (`onSelect`) or narrows the query (`refine`), never both. `refine`
 * rewrites the box and leaves the list open.
 */
export type Suggestion =
  | (SuggestionBase & { onSelect: () => void; refine?: never })
  | (SuggestionBase & { refine: string; onSelect?: never });

/**
 * `'completion'` means the component wrote the text (arrow-key completion); the caller must not
 * feed it back into the suggestion lookup, or the list narrows to that one entry.
 */
export type ChangeOrigin = 'typing' | 'completion';

// Identity key rather than index so the highlight survives a list refetch.
const keyOf = (s: Suggestion) => `${s.kind}\u0000${s.label}`;

// Search box that opens a suggestions dropdown once the query is long enough.
export function SearchSuggest({
  value,
  onChange,
  onSubmit,
  suggestions,
  placeholder,
  minChars = 2,
  width = 300,
  emptyLabel = 'No matches — Enter searches free text.',
  hint,
  id,
  loading = false,
  'aria-label': ariaLabel,
}: {
  value: string;
  onChange: (v: string, origin: ChangeOrigin) => void;
  onSubmit?: (v: string) => void;
  suggestions: Suggestion[];
  placeholder?: string;
  minChars?: number;
  /** Any CSS width; a bare number is px. Use "100%" to fill a form field. */
  width?: number | string;
  emptyLabel?: ReactNode;
  /** Persistent footer explaining syntax the suggestions alone would not teach. */
  hint?: ReactNode;
  /** Set when an external `<label htmlFor>` names the box instead of wrapping it. */
  id?: string;
  /** Lookups for the current text are pending; an empty list is not a "no matches" yet. */
  loading?: boolean;
  'aria-label'?: string;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);

  // Reaching an entry with a `completion` writes it into the box; `typedRef` keeps the typed text
  // so arrowing back restores it.
  const [activeKey, setActiveKey] = useState<string | null>(null);
  const typedRef = useRef(value);
  // The last value this box reported; any other `value` was set by the parent (cleared after a
  // pick, replaced by a saved view) and becomes the typed text.
  const emittedRef = useRef(value);
  const listId = useId();

  const emit = (text: string, origin: ChangeOrigin) => {
    emittedRef.current = text;
    onChange(text, origin);
  };

  useEffect(() => {
    if (value === emittedRef.current) return;
    emittedRef.current = value;
    typedRef.current = value;
  }, [value]);

  const showList = open && value.length >= minChars;
  const activeIndex =
    activeKey === null ? -1 : suggestions.findIndex((s) => keyOf(s) === activeKey);

  // Clears the highlight so `aria-activedescendant` never points at an unmounted option, and
  // reverts an uncommitted arrow-key completion to the typed text.
  const dismiss = () => {
    setActiveKey(null);
    setOpen(false);
    if (typedRef.current !== value) emit(typedRef.current, 'typing');
  };

  useDismiss(ref, open, dismiss);

  // Focus stays in the input while the list scrolls, so the highlighted option is scrolled into
  // view explicitly.
  useEffect(() => {
    if (activeIndex < 0) return;
    const option = listRef.current?.querySelector(`[data-option-index="${activeIndex}"]`);
    // jsdom does not implement scrollIntoView.
    option?.scrollIntoView?.({ block: 'nearest' });
  }, [activeIndex]);

  const moveTo = (index: number) => {
    const next = suggestions[index];
    setActiveKey(next ? keyOf(next) : null);
    // Stepping above the first entry restores the typed text.
    const text = next ? next.completion : typedRef.current;
    if (text !== undefined && text !== value) emit(text, 'completion');
  };

  // Shared by click and Enter. A `refine` entry rewrites the query (reported as 'typing' so the
  // caller's lookup re-runs) and keeps the list open and focused.
  const pick = (s: Suggestion) => {
    setActiveKey(null);
    if (s.refine !== undefined) {
      typedRef.current = s.refine;
      emit(s.refine, 'typing');
      inputRef.current?.focus();
      return;
    }
    s.onSelect();
    setOpen(false);
  };

  return (
    <div ref={ref} className="relative" style={{ width }}>
      <input
        ref={inputRef}
        id={id}
        aria-label={ariaLabel}
        value={value}
        placeholder={placeholder}
        role="combobox"
        aria-expanded={showList}
        aria-autocomplete="list"
        aria-controls={showList ? listId : undefined}
        aria-activedescendant={activeIndex >= 0 ? `${listId}-${activeIndex}` : undefined}
        onChange={(e) => {
          typedRef.current = e.target.value;
          setActiveKey(null);
          emit(e.target.value, 'typing');
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onKeyDown={(e) => {
          // Mid-composition keys belong to the IME.
          if (e.nativeEvent.isComposing) return;
          if (e.key === 'ArrowDown' && showList && suggestions.length > 0) {
            e.preventDefault();
            moveTo(Math.min(activeIndex + 1, suggestions.length - 1));
            return;
          }
          if (e.key === 'ArrowUp' && showList && suggestions.length > 0) {
            e.preventDefault();
            moveTo(activeIndex <= 0 ? -1 : activeIndex - 1);
            return;
          }
          if (e.key === 'Escape' && showList) {
            e.preventDefault();
            dismiss();
            return;
          }
          if (e.key === 'Enter') {
            if (showList && activeIndex >= 0) {
              e.preventDefault();
              pick(suggestions[activeIndex]);
              return;
            }
            onSubmit?.(value);
            setActiveKey(null);
            setOpen(false);
          }
        }}
        className="w-full rounded-input border border-bd3 bg-sf px-3 py-1.5 text-[13px] text-tx1 outline-none focus:border-gold"
      />
      {showList && (
        <div
          ref={listRef}
          style={{ boxShadow: 'var(--sh-pop)' }}
          className="absolute left-0 right-0 z-30 mt-1 max-h-72 overflow-y-auto rounded-input border border-bd1 bg-sf py-1"
        >
          {/* Listbox so `aria-activedescendant` has a target and the highlight is announced. */}
          <div id={listId} role="listbox" aria-label="Suggestions">
            {suggestions.map((s, i) => (
              <button
                key={keyOf(s)}
                id={`${listId}-${i}`}
                data-option-index={i}
                type="button"
                role="option"
                aria-selected={i === activeIndex}
                // aria-activedescendant combobox: the input keeps focus and Tab leaves the widget.
                tabIndex={-1}
                onClick={() => pick(s)}
                className={cn(
                  'flex w-full items-center gap-2 px-3 py-1.5 text-left hover:bg-hl',
                  i === activeIndex && 'bg-hl',
                )}
              >
                <span className="rounded-pill bg-goldbg px-1.5 py-0.5 text-[11px] text-gold-tx">
                  {s.kind}
                </span>
                <span className="font-mono text-[13px] text-tx1">{s.label}</span>
                {s.note && <span className="ml-auto text-[12px] text-tx4">{s.note}</span>}
              </button>
            ))}
          </div>
          {suggestions.length === 0 && (
            <div className="px-3 py-2 text-[13px] text-tx4" aria-live="polite">
              {loading ? 'Searching…' : emptyLabel}
            </div>
          )}
          {hint && (
            <div className="mt-1 border-t border-bd1 px-3 pb-0.5 pt-1.5 text-[12px] leading-snug text-tx4">
              {hint}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
