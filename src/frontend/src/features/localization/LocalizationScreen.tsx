import { useMemo, useState } from 'react';
import { useAuth } from '@/lib/auth/AuthContext';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardBody } from '@/components/app/Card';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { DropZone } from '@/components/app/DropZone';
import { Button } from '@/components/app/Button';
import { TextInput } from '@/components/app/TextInput';
import { useToast } from '@/components/app/toast';
import {
  getLocalizationClient,
  type LocalizationString,
  type ParserString,
  type EditorString,
} from '@/lib/wasm/localizationClient';
import { UserText } from '@/components/app/UserText';
import { toStringsXml, toCsv, downloadBlob } from './exporters';
import { isDotNetAssembly } from './assembly';

type Tab = 'localizer' | 'parser' | 'editor';

const TABS: { value: Tab; label: string }[] = [
  { value: 'localizer', label: 'Localizer' },
  { value: 'parser', label: 'Localization Parser' },
  { value: 'editor', label: 'Assembly String Editor' },
];

const LANGUAGES = [
  'English',
  'German',
  'French',
  'Spanish',
  'Italian',
  'Polish',
  'Russian',
  'Turkish',
  'Simplified Chinese',
  'Traditional Chinese',
  'Japanese',
  'Korean',
  'Portuguese',
];

// Anonymous-accessible; parsing runs client-side in the wasm localization client.
export function LocalizationScreen() {
  const { tenantId } = useAuth();
  const toast = useToast();
  const client = getLocalizationClient();
  const isTerraria = tenantId === 5;

  const [tab, setTab] = useState<Tab>(isTerraria ? 'parser' : 'localizer');
  const [fileName, setFileName] = useState<string | null>(null);
  const [file, setFile] = useState<File | null>(null);
  const [locRows, setLocRows] = useState<LocalizationString[]>([]);
  const [parserRows, setParserRows] = useState<ParserString[]>([]);
  const [editorRows, setEditorRows] = useState<EditorString[]>([]);
  const [language, setLanguage] = useState('English');
  const [fileError, setFileError] = useState<string | null>(null);
  const [parsing, setParsing] = useState(false);

  // Localizer is Bannerlord-only (TaleWorlds string format).
  const localizerDisabled = isTerraria;
  const effectiveTab = tab === 'localizer' && localizerDisabled ? 'parser' : tab;

  const count = useMemo(() => {
    if (effectiveTab === 'localizer') return locRows.length;
    if (effectiveTab === 'parser') return parserRows.length;
    return editorRows.length;
  }, [effectiveTab, locRows, parserRows, editorRows]);

  const onFiles = async (files: File[]) => {
    const f = files[0];
    if (!f) return;
    clear();
    if (files.length > 1) {
      setFileError(
        `${files.length} files were dropped. These tools read one assembly at a time — drop a single .dll.`,
      );
      return;
    }
    if (!isDotNetAssembly(new Uint8Array(await f.arrayBuffer()))) {
      setFileError(`${f.name} is not a .NET assembly. Drop a mod .dll built for .NET.`);
      return;
    }
    setParsing(true);
    try {
      if (effectiveTab === 'localizer') setLocRows(await client.parseLocalizations(f));
      else if (effectiveTab === 'parser') setParserRows(await client.parseAllStrings(f));
      else setEditorRows(await client.extractEditableStrings(f));
      setFile(f);
      setFileName(f.name);
    } catch (e) {
      setFileError(
        `Could not read ${f.name}: ${e instanceof Error && e.message ? e.message : 'the assembly could not be parsed.'}`,
      );
    } finally {
      setParsing(false);
    }
  };

  const clear = () => {
    setLocRows([]);
    setParserRows([]);
    setEditorRows([]);
    setFileName(null);
    setFile(null);
    setFileError(null);
  };

  const doExport = async () => {
    if (effectiveTab === 'localizer') {
      downloadBlob('strings.xml', toStringsXml(locRows), 'application/xml');
    } else if (effectiveTab === 'parser') {
      downloadBlob('strings.csv', toCsv(parserRows), 'text/csv');
    } else if (file) {
      try {
        const bytes = await client.applyStringEdits(file, editorRows);
        downloadBlob(file.name, bytes, 'application/octet-stream');
      } catch (e) {
        toast.show(
          `Failed to export assembly: ${e instanceof Error ? e.message : String(e)}`,
          'error',
        );
      }
    }
  };

  const exportLabel =
    effectiveTab === 'localizer'
      ? 'Export as XML'
      : effectiveTab === 'parser'
        ? 'Export as CSV'
        : 'Export Assembly';

  const subtitle =
    effectiveTab === 'localizer'
      ? 'Extract TaleWorlds localization strings and produce a translated strings.xml.'
      : effectiveTab === 'parser'
        ? 'List every string literal in an assembly and export as CSV.'
        : 'Edit string literals, IL operands and attribute args, then re-emit the assembly.';

  return (
    <div className="pb-6">
      <PageHeader title="Localization" subtitle={subtitle} />

      <div className="px-6 py-2">
        <SegmentedControl
          segments={TABS.map((t) =>
            t.value === 'localizer' && localizerDisabled
              ? { ...t, label: `${t.label} (Bannerlord only)` }
              : t,
          )}
          value={effectiveTab}
          onChange={(v) => {
            if (v === 'localizer' && localizerDisabled) return;
            setTab(v);
            clear();
          }}
        />
      </div>

      <div className="px-6 py-2">
        <DropZone
          accept=".dll"
          multiple={false}
          hint="Drop your mod .dll here (one assembly at a time)"
          onFiles={(files) => void onFiles(files)}
        />
        {parsing && <p className="mt-2 text-[13px] text-tx3">Reading the assembly…</p>}
        {fileError && (
          <p role="alert" className="mt-2 text-[13px] text-danger">
            {fileError}
          </p>
        )}
      </div>

      {fileName && (
        <div className="px-6 py-2">
          <Card>
            <div className="flex min-w-0 flex-wrap items-center gap-3 border-b border-bd2 px-4 py-3">
              <UserText className="font-mono text-[13px] text-tx1">{fileName}</UserText>
              <span className="text-[13px] text-tx3">
                {count} string{count === 1 ? '' : 's'} found
              </span>
              {effectiveTab === 'localizer' && (
                <select
                  aria-label="Target language"
                  value={language}
                  onChange={(e) => setLanguage(e.target.value)}
                  className="rounded-input border border-bd3 bg-sf px-2 py-1 text-[13px]"
                >
                  {LANGUAGES.map((l) => (
                    <option key={l}>{l}</option>
                  ))}
                </select>
              )}
              <div className="ml-auto flex items-center gap-2">
                <Button variant="ghost" onClick={clear}>
                  Clear
                </Button>
                <Button variant="primary" disabled={count === 0} onClick={doExport}>
                  {exportLabel}
                </Button>
              </div>
            </div>
            <CardBody className="p-0">
              {effectiveTab === 'localizer' && (
                <LocalizerTable rows={locRows} onChange={setLocRows} />
              )}
              {effectiveTab === 'parser' && <ParserTable rows={parserRows} />}
              {effectiveTab === 'editor' && (
                <EditorTable rows={editorRows} onChange={setEditorRows} />
              )}
            </CardBody>
          </Card>
        </div>
      )}
    </div>
  );
}

function LocalizerTable({
  rows,
  onChange,
}: {
  rows: LocalizationString[];
  onChange: (rows: LocalizationString[]) => void;
}) {
  return (
    <table className="w-full text-[13px]">
      <thead>
        <tr className="border-b border-bd2 bg-sf2 text-left text-[12px] font-medium text-tx3">
          <th className="px-4 py-2">Id</th>
          <th className="px-2 py-2">Original</th>
          <th className="px-2 py-2">Translation</th>
        </tr>
      </thead>
      <tbody>
        {rows.map((r, i) => (
          <tr key={i} className="border-b border-bd2 last:border-0">
            <td className="px-4 py-1.5 font-mono text-[12px] text-tx2">{r.key}</td>
            <td className="px-2 py-1.5 text-tx1">{r.original}</td>
            <td className="px-2 py-1.5">
              <TextInput
                className="w-full py-1"
                value={r.translation}
                onChange={(e) => {
                  const next = [...rows];
                  next[i] = { ...r, translation: e.target.value };
                  onChange(next);
                }}
              />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function ParserTable({ rows }: { rows: ParserString[] }) {
  return (
    <table className="w-full text-[13px]">
      <thead>
        <tr className="border-b border-bd2 bg-sf2 text-left text-[12px] font-medium text-tx3">
          <th className="px-4 py-2">Assembly</th>
          <th className="px-2 py-2">Text</th>
        </tr>
      </thead>
      <tbody>
        {rows.map((r, i) => (
          <tr key={i} className="border-b border-bd2 last:border-0">
            <td className="px-4 py-1.5 font-mono text-[12px] text-tx2">{r.assembly}</td>
            <td className="px-2 py-1.5 text-tx1">{r.text}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function EditorTable({
  rows,
  onChange,
}: {
  rows: EditorString[];
  onChange: (rows: EditorString[]) => void;
}) {
  return (
    <table className="w-full text-[13px]">
      <thead>
        <tr className="border-b border-bd2 bg-sf2 text-left text-[12px] font-medium text-tx3">
          <th className="px-4 py-2">Assembly</th>
          <th className="px-2 py-2">Text</th>
          <th className="px-2 py-2">Location</th>
        </tr>
      </thead>
      <tbody>
        {rows.map((r, i) => (
          <tr key={i} className="border-b border-bd2 last:border-0">
            <td className="px-4 py-1.5 font-mono text-[12px] text-tx2">{r.assembly}</td>
            <td className="px-2 py-1.5">
              <TextInput
                className="w-full py-1"
                value={r.text}
                onChange={(e) => {
                  const next = [...rows];
                  next[i] = { ...r, text: e.target.value };
                  onChange(next);
                }}
              />
            </td>
            <td className="px-2 py-1.5 font-mono text-[12px] text-tx3">{r.location}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
