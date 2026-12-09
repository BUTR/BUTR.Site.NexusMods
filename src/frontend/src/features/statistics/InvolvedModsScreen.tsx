import { X } from 'lucide-react';
import { useState, type KeyboardEvent } from 'react';
import { useAuth } from '@/lib/auth/AuthContext';
import { useInvolvedMods } from '@/features/statistics/api';
import { useMods } from '@/features/mods/api';
import {
  useAutocompleteGameVersions,
  useAutocompleteModuleIds,
} from '@/api/generated/autocomplete/autocomplete';
import { unwrap } from '@/api/http';
import { useDebounced } from '@/lib/useDebounced';
import { cn } from '@/lib/cn';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { LineChart } from '@/components/app/charts/LineChart';
import { UserText } from '@/components/app/UserText';

const SOURCE_MODES = [
  { value: 'mods', label: 'Your mods' },
  { value: 'manual', label: 'Manual' },
] as const;
type SourceMode = (typeof SOURCE_MODES)[number]['value'];

const SELECT_CLASS =
  'w-full rounded-input border border-bd3 bg-sf px-2 py-1.5 text-[13px] text-tx1 outline-none focus:border-gold';

function useGameVersionSuggestions(draft: string): string[] {
  const q = useDebounced(draft.trim());
  const query = useAutocompleteGameVersions(
    { 'game-version': q },
    { query: { enabled: q.length >= 1 } },
  );
  return q.length >= 1 && query.data ? (unwrap<string[] | null>(query.data) ?? []) : [];
}

function useModuleIdSuggestions(draft: string): string[] {
  const q = useDebounced(draft.trim());
  const query = useAutocompleteModuleIds({ 'module-id': q }, { query: { enabled: q.length >= 1 } });
  return q.length >= 1 && query.data ? (unwrap<string[] | null>(query.data) ?? []) : [];
}

function TagInput({
  label,
  required,
  placeholder,
  tags,
  onAdd,
  onRemove,
  useSuggest,
}: {
  label: string;
  required?: boolean;
  placeholder: string;
  tags: string[];
  onAdd: (value: string) => void;
  onRemove: (value: string) => void;
  useSuggest: (draft: string) => string[];
}) {
  const [draft, setDraft] = useState('');
  const suggestions = useSuggest(draft)
    .filter((s) => !tags.includes(s))
    .slice(0, 8);

  const add = (value: string) => {
    if (value && !tags.includes(value)) onAdd(value);
    setDraft('');
  };

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      add(draft.trim());
    } else if (e.key === 'Backspace' && draft === '' && tags.length > 0) {
      onRemove(tags[tags.length - 1]);
    }
  };

  return (
    <label className="relative block min-w-0">
      <span className="mb-1 block text-[12px] font-medium text-tx2">
        {label}
        {required && <span className="ml-0.5 text-gold-tx">*</span>}
      </span>
      <div className="flex min-w-0 flex-wrap items-center gap-1.5 rounded-input border border-bd3 bg-sf px-2 py-1.5 focus-within:border-gold">
        {tags.map((tag) => (
          <span
            key={tag}
            className="inline-flex min-w-0 max-w-full items-center gap-1 rounded-pill bg-goldbg px-2 py-0.5 font-mono text-[12px] text-gold-tx"
          >
            <UserText>{tag}</UserText>
            <button
              type="button"
              aria-label={`Remove ${tag}`}
              onClick={() => onRemove(tag)}
              className="flex h-4 w-4 shrink-0 items-center justify-center text-gold-tx/70 transition-colors hover:text-gold-tx"
            >
              <X size={12} />
            </button>
          </span>
        ))}
        <input
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={onKeyDown}
          onBlur={() => add(draft.trim())}
          placeholder={tags.length === 0 ? placeholder : ''}
          className="min-w-[8rem] flex-1 bg-transparent px-1 py-0.5 text-[13px] text-tx1 outline-none placeholder:text-tx4"
        />
      </div>
      {suggestions.length > 0 && (
        <ul className="absolute left-0 right-0 top-full z-20 mt-1 overflow-hidden rounded-input border border-bd2 bg-sf shadow-pop">
          {suggestions.map((s) => (
            <li key={s}>
              <button
                type="button"
                // mousedown beats the input's blur-commit, which would swallow the click.
                onMouseDown={(e) => {
                  e.preventDefault();
                  add(s);
                }}
                className="flex w-full min-w-0 px-2.5 py-1.5 text-left font-mono text-[13px] text-tx1 hover:bg-hl"
              >
                <UserText>{s}</UserText>
              </button>
            </li>
          ))}
        </ul>
      )}
    </label>
  );
}

export function InvolvedModsScreen() {
  const { tenantId } = useAuth();

  const [sourceMode, setSourceMode] = useState<SourceMode>('mods');
  const [selectedModKey, setSelectedModKey] = useState('');
  const [gameVersions, setGameVersions] = useState<string[]>([]);
  const [moduleIds, setModuleIds] = useState<string[]>([]);

  const { mods } = useMods(1, 200);
  const modsWithModules = mods.filter((m) => m.modules.length > 0);

  // Picking a mod applies all of its linked module ids as the filter; game versions stay separate.
  const pickMod = (key: string) => {
    setSelectedModKey(key);
    const mod = modsWithModules.find((m) => m.modId === key);
    setModuleIds(mod ? mod.modules.map((md) => md.id) : []);
  };

  // Reset the filters when the tenant changes (adjust-state-during-render).
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setGameVersions([]);
    setModuleIds([]);
    setSelectedModKey('');
  }

  const { data, query } = useInvolvedMods(gameVersions, moduleIds);

  const [hidden, setHidden] = useState<Set<string>>(new Set());
  const [seriesKey, setSeriesKey] = useState('');
  const currentKey = `${gameVersions.join(',')}|${moduleIds.join(',')}`;
  if (currentKey !== seriesKey) {
    setSeriesKey(currentKey);
    setHidden(new Set());
  }
  const toggleSeries = (label: string) =>
    setHidden((prev) => {
      const next = new Set(prev);
      if (next.has(label)) next.delete(label);
      else next.add(label);
      return next;
    });
  const visibleSeries = data.series.filter((s) => !hidden.has(s.label));

  const missingRequired = moduleIds.length === 0;

  return (
    <div className="pb-6">
      <PageHeader
        title="Involved Mods"
        subtitle="Compare mod stability across game versions to spot regressions"
      />

      <div className="px-6 py-2">
        <Card>
          <CardHeader>
            <CardTitle>Filter</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            <SegmentedControl segments={SOURCE_MODES} value={sourceMode} onChange={setSourceMode} />
            <div className="grid gap-4 md:grid-cols-2">
              <TagInput
                label="Game versions"
                placeholder="All versions (add to filter, e.g. v1.2.12)"
                tags={gameVersions}
                onAdd={(v) => setGameVersions((xs) => [...xs, v])}
                onRemove={(v) => setGameVersions((xs) => xs.filter((x) => x !== v))}
                useSuggest={useGameVersionSuggestions}
              />
              {sourceMode === 'mods' ? (
                <label className="block">
                  <span className="mb-1 block text-[12px] font-medium text-tx2">
                    Mod<span className="ml-0.5 text-gold-tx">*</span>
                  </span>
                  <select
                    value={selectedModKey}
                    onChange={(e) => pickMod(e.target.value)}
                    className={SELECT_CLASS}
                  >
                    <option value="">
                      {modsWithModules.length === 0 ? 'No mods with module ids' : 'Select a mod…'}
                    </option>
                    {modsWithModules.map((m) => (
                      <option key={m.modId} value={m.modId}>
                        {m.name} ({m.modules.length} module{m.modules.length === 1 ? '' : 's'})
                      </option>
                    ))}
                  </select>
                  {selectedModKey && moduleIds.length > 0 && (
                    <span className="mt-1 block break-all font-mono text-[11px] text-tx4">
                      {moduleIds.join(', ')}
                    </span>
                  )}
                </label>
              ) : (
                <TagInput
                  label="Module ids"
                  required
                  placeholder="Add module… (e.g. Bannerlord.Harmony)"
                  tags={moduleIds}
                  onAdd={(v) => setModuleIds((xs) => [...xs, v])}
                  onRemove={(v) => setModuleIds((xs) => xs.filter((x) => x !== v))}
                  useSuggest={useModuleIdSuggestions}
                />
              )}
            </div>
            {missingRequired && (
              <p className="text-[12px] text-danger">
                {sourceMode === 'mods'
                  ? modsWithModules.length === 0
                    ? 'None of your mods has a module id yet. Switch to Manual to chart module ids directly.'
                    : 'Select a mod. Game versions are optional — leave empty to chart all.'
                  : 'Add at least one module id. Game versions are optional — leave empty to chart all.'}
              </p>
            )}
          </CardBody>
        </Card>
      </div>

      {!missingRequired && (
        <div className="px-6 py-2">
          <Card>
            <CardHeader>
              <CardTitle>Stability % across mod versions</CardTitle>
            </CardHeader>
            <CardBody>
              {data.series.length === 0 ? (
                <p className="py-8 text-center text-[13px] text-tx3">
                  {query.isFetching ? 'Loading…' : 'No stability data for these filters.'}
                </p>
              ) : (
                <>
                  <div className="mb-3 flex flex-wrap items-center gap-x-4 gap-y-1.5">
                    {data.series.map((s) => {
                      const isHidden = hidden.has(s.label);
                      return (
                        <button
                          key={s.label}
                          type="button"
                          aria-pressed={!isHidden}
                          onClick={() => toggleSeries(s.label)}
                          title={isHidden ? 'Show series' : 'Hide series'}
                          className={cn(
                            'flex min-w-0 max-w-full items-center gap-1.5 text-[12px] transition-opacity',
                            isHidden ? 'text-tx4 line-through' : 'text-tx2',
                          )}
                        >
                          <span
                            className="h-2.5 w-2.5 shrink-0 rounded-full"
                            style={{
                              background: isHidden ? 'transparent' : s.color,
                              boxShadow: isHidden ? `inset 0 0 0 1.5px ${s.color}` : undefined,
                            }}
                          />
                          <UserText title={null}>{s.label}</UserText>
                        </button>
                      );
                    })}
                    {hidden.size > 0 && (
                      <button
                        type="button"
                        onClick={() => setHidden(new Set())}
                        className="text-[12px] text-gold-tx hover:underline"
                      >
                        Show all
                      </button>
                    )}
                  </div>
                  {visibleSeries.length === 0 ? (
                    <p className="py-8 text-center text-[13px] text-tx3">
                      All series hidden — click a label above to show it.
                    </p>
                  ) : (
                    <LineChart
                      series={visibleSeries}
                      xLabels={data.xLabels}
                      yMax={100}
                      showAllXLabels
                    />
                  )}
                </>
              )}
            </CardBody>
          </Card>
        </div>
      )}
    </div>
  );
}
