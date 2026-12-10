import { Activity } from 'lucide-react';
import { useId, useState } from 'react';
import { useAuth } from '@/lib/auth/AuthContext';
import {
  useNexusModsActivity,
  parseNexusModsModId,
  type ActivityGrain,
} from '@/features/statistics/api';
import { TENANTS } from '@/lib/tenant';
import { useMods } from '@/features/mods/api';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { TextInput } from '@/components/app/TextInput';
import { SearchSuggest, type ChangeOrigin, type Suggestion } from '@/components/app/SearchSuggest';
import { useAutocompleteModuleIds } from '@/api/generated/autocomplete/autocomplete';
import { unwrap } from '@/api/http';
import { useDebounced } from '@/lib/useDebounced';
import { StatTile } from '@/components/app/StatTile';
import { LineChart, type ChartMarker, type LineSeries } from '@/components/app/charts/LineChart';
import { GAME_RELEASES } from '@/features/statistics/gameReleases';

const DOWNLOADS_COLOR = '#7a9e7e';
const UNIQUE_COLOR = '#4a6fa5';
const PAGEVIEWS_COLOR = '#b0a069';
const CRASHES_COLOR = '#b3452e';
const MOD_RELEASE_COLOR = '#8b6fa5';

const GRAINS: { value: ActivityGrain; label: string }[] = [
  { value: 'daily', label: 'Daily' },
  { value: 'monthly', label: 'Monthly' },
];

const isoDate = (d: Date) => d.toISOString().slice(0, 10);

function useModuleIdSuggestions(draft: string, apply: (id: string) => void): Suggestion[] {
  const q = useDebounced(draft.trim());
  const enabled = q.length >= 2;
  const query = useAutocompleteModuleIds(
    { 'module-id': q },
    // Keeps the last list up while the next lookup lands, rather than flashing the empty state.
    { query: { enabled, placeholderData: (prev) => prev } },
  );
  const ids = enabled && query.data ? (unwrap<string[] | null>(query.data) ?? []) : [];
  return ids.map((id) => ({
    kind: 'Module',
    label: id,
    completion: id,
    onSelect: () => apply(id),
  }));
}

// Provider key on a mod's sources; mirrors MOD_PROVIDERS in features/mods/providers.ts.
const NEXUSMODS_PROVIDER = 'NexusModsMod';

const SOURCE_MODES = [
  { value: 'mods', label: 'Your mods' },
  { value: 'manual', label: 'Manual' },
] as const;
type SourceMode = (typeof SOURCE_MODES)[number]['value'];

const SELECT_CLASS =
  'w-full rounded-input border border-bd3 bg-sf px-2 py-1.5 text-[13px] text-tx1 outline-none focus:border-gold';

// A wrapping <label> names its control implicitly, which only works when the control is the only
// child; pass `htmlFor` when children bring extra markup (e.g. a suggestions dropdown) along.
function Field({
  label,
  htmlFor,
  children,
}: {
  label: string;
  htmlFor?: string;
  children: React.ReactNode;
}) {
  const text = <span className="mb-1 block text-[12px] font-medium text-tx2">{label}</span>;
  return htmlFor ? (
    <div className="block">
      <label htmlFor={htmlFor}>{text}</label>
      {children}
    </div>
  ) : (
    <label className="block">
      {text}
      {children}
    </label>
  );
}

export function NexusModsActivityScreen() {
  const { tenantId } = useAuth();

  const [grain, setGrain] = useState<ActivityGrain>('daily');
  const [sourceMode, setSourceMode] = useState<SourceMode>('mods');
  const [selectedModKey, setSelectedModKey] = useState('');
  const [modUrl, setModUrl] = useState('');
  const [moduleId, setModuleId] = useState('');
  const [from, setFrom] = useState(() => isoDate(new Date(Date.now() - 30 * 86_400_000)));
  const [to, setTo] = useState(() => isoDate(new Date()));
  const [linkedOnly, setLinkedOnly] = useState(true);
  const moduleFieldId = useId();
  // Tracks typed text only: re-querying on the id written in by arrow-key completion would narrow
  // the suggestion list down to that one match, putting the rest out of reach.
  const [moduleLookup, setModuleLookup] = useState('');
  const onModuleIdChange = (v: string, origin: ChangeOrigin) => {
    setModuleId(v);
    if (origin !== 'completion') setModuleLookup(v);
  };
  const moduleSuggestions = useModuleIdSuggestions(moduleLookup, (id) => {
    setModuleId(id);
    setModuleLookup(id);
  });

  const { mods } = useMods(1, 200);
  const nexusMods = mods.filter((m) => m.sources.some((s) => s.provider === NEXUSMODS_PROVIDER));
  const selectedMod = nexusMods.find((m) => m.modId === selectedModKey) ?? null;

  const pickMod = (key: string) => {
    setSelectedModKey(key);
    const mod = nexusMods.find((m) => m.modId === key);
    setModUrl(mod?.sources.find((s) => s.provider === NEXUSMODS_PROVIDER)?.id ?? '');
    setModuleId(mod?.modules[0]?.id ?? '');
    setModuleLookup(mod?.modules[0]?.id ?? '');
  };

  // Reset the grain and the mod picker when the tenant changes (adjust-state-during-render).
  const [loadedTenant, setLoadedTenant] = useState(tenantId);
  if (tenantId !== loadedTenant) {
    setLoadedTenant(tenantId);
    setGrain('daily');
    setSelectedModKey('');
    setModUrl('');
    setModuleId('');
    setModuleLookup('');
  }

  const modId = parseNexusModsModId(modUrl);
  const { data, enabled, query } = useNexusModsActivity({
    gameId: TENANTS[tenantId]?.nexusModsGameId ?? 0,
    grain,
    modId,
    moduleId,
    from,
    to,
    linkedOnly,
  });

  const dlTotal = data?.dlTotal ?? 0;
  const crTotal = data?.crTotal ?? 0;
  const per1k = dlTotal > 0 ? (crTotal / dlTotal) * 1000 : 0;
  const per1kLabel = per1k.toFixed(1);

  const series: LineSeries[] = data
    ? [
        { label: 'Downloads', color: DOWNLOADS_COLOR, points: data.downloads },
        // Unique downloads exist only for the monthly grain (the source is cumulative monthly).
        ...(data.uniqueDownloads
          ? [{ label: 'Unique downloads', color: UNIQUE_COLOR, points: data.uniqueDownloads }]
          : []),
        { label: 'Page views', color: PAGEVIEWS_COLOR, points: data.pageViews },
        // Crash counts are tiny next to downloads, so they get their own right-hand axis.
        { label: 'Crash reports', color: CRASHES_COLOR, points: data.crashes, axis: 'right' },
      ]
    : [];

  // Releases sharing an axis slot (same day, or same month on the monthly grain) fold into one
  // marker with a combined label; releases outside the axis range resolve to index -1 and drop out.
  const toMarkers = (items: { date: string; label: string }[], color?: string): ChartMarker[] => {
    if (!data) return [];
    const byIndex = new Map<number, string[]>();
    for (const it of items) {
      const key = grain === 'daily' ? it.date : `${it.date.slice(0, 7)}-01`;
      const index = data.dates.indexOf(key);
      if (index >= 0) byIndex.set(index, [...(byIndex.get(index) ?? []), it.label]);
    }
    return [...byIndex].map(([index, labels]) => ({ index, label: labels.join(', '), color }));
  };
  const gameMarkers = toMarkers(
    (GAME_RELEASES[tenantId] ?? []).map((r) => ({ date: r.date, label: r.version })),
  );
  const modMarkers = toMarkers(
    (data?.releases ?? []).map((r) => ({ date: r.date, label: r.version })),
    MOD_RELEASE_COLOR,
  );
  const releaseMarkers = [...gameMarkers, ...modMarkers];

  return (
    <div className="pb-6">
      <PageHeader
        title="Nexus Mods Activity"
        subtitle="Downloads vs crash reports for a Nexus Mods mod over time"
      />

      <div className="px-6 py-2">
        <SegmentedControl segments={GRAINS} value={grain} onChange={setGrain} />
      </div>

      <div className="px-6 py-2">
        <Card>
          <CardHeader>
            <CardTitle>Source</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            <SegmentedControl segments={SOURCE_MODES} value={sourceMode} onChange={setSourceMode} />
            <div className="grid gap-4 md:grid-cols-2">
              {sourceMode === 'mods' ? (
                <>
                  <Field label="Mod *">
                    <select
                      value={selectedModKey}
                      onChange={(e) => pickMod(e.target.value)}
                      className={SELECT_CLASS}
                    >
                      <option value="">
                        {nexusMods.length === 0 ? 'No Nexus Mods-linked mods' : 'Select a mod…'}
                      </option>
                      {nexusMods.map((m) => {
                        const id = m.sources.find((s) => s.provider === NEXUSMODS_PROVIDER)?.id;
                        return (
                          <option key={m.modId} value={m.modId}>
                            {m.name} (#{id})
                          </option>
                        );
                      })}
                    </select>
                  </Field>
                  <Field label="Module ID *">
                    <select
                      value={moduleId}
                      onChange={(e) => setModuleId(e.target.value)}
                      disabled={!selectedMod}
                      className={SELECT_CLASS}
                    >
                      {!selectedMod ? (
                        <option value="">Select a mod first</option>
                      ) : selectedMod.modules.length === 0 ? (
                        <option value="">No module ids linked to this mod</option>
                      ) : (
                        selectedMod.modules.map((md) => (
                          <option key={md.id} value={md.id}>
                            {md.id}
                          </option>
                        ))
                      )}
                    </select>
                  </Field>
                </>
              ) : (
                <>
                  <Field label="Nexus Mods Mod Url or id *">
                    <TextInput
                      value={modUrl}
                      onChange={(e) => setModUrl(e.target.value)}
                      placeholder="https://nexusmods.com/mountandblade2bannerlord/mods/1"
                      className="w-full"
                    />
                  </Field>
                  <Field label="Module ID *" htmlFor={moduleFieldId}>
                    {/* Suggestions come from recorded module ids; a typo would otherwise yield an
                      empty chart with no indication that the id does not exist. */}
                    <SearchSuggest
                      id={moduleFieldId}
                      value={moduleId}
                      onChange={onModuleIdChange}
                      suggestions={moduleSuggestions}
                      placeholder="Bannerlord.Harmony"
                      width="100%"
                    />
                  </Field>
                </>
              )}
              <Field label="Date range *">
                <div className="flex items-center gap-2">
                  <TextInput
                    mono
                    value={from}
                    onChange={(e) => setFrom(e.target.value)}
                    placeholder="YYYY-MM-DD"
                    className="w-full"
                  />
                  <span className="text-tx3">→</span>
                  <TextInput
                    mono
                    value={to}
                    onChange={(e) => setTo(e.target.value)}
                    placeholder="YYYY-MM-DD"
                    className="w-full"
                  />
                </div>
              </Field>
              <label className="flex items-center gap-2 self-end pb-1.5 text-[13px] text-tx2">
                <input
                  type="checkbox"
                  checked={linkedOnly}
                  onChange={(e) => setLinkedOnly(e.target.checked)}
                />
                Only crash reports linked to this Nexus Mods mod ID
              </label>
            </div>
          </CardBody>
        </Card>
      </div>

      {!enabled ? (
        <div className="mx-6 mt-2 flex flex-col items-center gap-2 rounded-card border border-dashed border-bd1 px-6 py-12 text-center">
          <Activity size={20} className="text-tx5" />
          <p className="text-[13px] text-tx2">
            Pick a mod, a module ID and a date range to chart downloads against crash reports
          </p>
          <p className="text-[12px] text-tx4">
            On the Manual tab, a Nexus Mods mod URL or ID works too
          </p>
        </div>
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 px-6 py-2 sm:grid-cols-3 lg:grid-cols-5">
            <StatTile label="Downloads" value={dlTotal.toLocaleString()} />
            {data?.uniqueTotal != null && (
              <StatTile label="Unique downloads" value={data.uniqueTotal.toLocaleString()} />
            )}
            <StatTile label="Page views" value={(data?.pageViewsTotal ?? 0).toLocaleString()} />
            <StatTile label="Crash reports" value={crTotal.toLocaleString()} />
            <StatTile
              label="Crashes per 1k downloads"
              value={per1kLabel}
              tone={per1k > 12 ? 'red' : 'green'}
            />
          </div>

          <div className="px-6 py-2">
            <Card>
              <CardHeader>
                <CardTitle>Activity over time</CardTitle>
              </CardHeader>
              <CardBody>
                {!data ? (
                  <p className="py-8 text-center text-[13px] text-tx3">
                    {query.isFetching ? 'Loading…' : 'No data.'}
                  </p>
                ) : (
                  <>
                    <div className="mb-3 flex flex-wrap items-center gap-4 text-[12px] text-tx2">
                      {series.map((s) => (
                        <span key={s.label} className="flex items-center gap-1.5">
                          <span
                            className="h-2.5 w-2.5 rounded-full"
                            style={{ background: s.color }}
                          />
                          {s.label}
                          {s.axis === 'right' && <span className="text-tx4">(right axis)</span>}
                        </span>
                      ))}
                      {gameMarkers.length > 0 && (
                        <span className="flex items-center gap-1.5">
                          <span
                            className="h-3 w-px"
                            style={{
                              background:
                                'repeating-linear-gradient(to bottom, var(--gold) 0 3px, transparent 3px 5px)',
                            }}
                          />
                          Game release
                        </span>
                      )}
                      {modMarkers.length > 0 && (
                        <span className="flex items-center gap-1.5">
                          <span
                            className="h-3 w-px"
                            style={{
                              background: `repeating-linear-gradient(to bottom, ${MOD_RELEASE_COLOR} 0 3px, transparent 3px 5px)`,
                            }}
                          />
                          Mod release
                        </span>
                      )}
                    </div>
                    <LineChart series={series} xLabels={data.xLabels} markers={releaseMarkers} />
                  </>
                )}
              </CardBody>
            </Card>
          </div>
        </>
      )}
    </div>
  );
}
