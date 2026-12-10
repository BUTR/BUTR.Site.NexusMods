import Papa from 'papaparse';
import type { LocalizationString, ParserString } from '@/lib/wasm/localizationClient';

export function downloadBlob(name: string, data: string | Uint8Array, mime: string): void {
  // Uint8Array is a valid BlobPart at runtime; the cast bridges an ArrayBufferLike/ArrayBuffer
  // mismatch in lib.dom typings.
  const url = URL.createObjectURL(new Blob([data as BlobPart], { type: mime }));
  const a = document.createElement('a');
  a.href = url;
  a.download = name;
  a.click();
  URL.revokeObjectURL(url);
}

// Bannerlord localization XML (TaleWorlds `strings.xml` format).
export function toStringsXml(rows: LocalizationString[]): string {
  const esc = (s: string) =>
    s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const strings = rows
    .map((r) => `      <string id="${esc(r.key)}" text="${esc(r.translation || r.original)}" />`)
    .join('\n');
  return `<?xml version="1.0" encoding="utf-8"?>
<base xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" type="string">
  <tags>
    <tag language="English" />
  </tags>
  <strings>
${strings}
  </strings>
</base>`;
}

export function toCsv(rows: ParserString[]): string {
  return Papa.unparse(
    rows.map((r) => ({ Assembly: r.assembly, Text: r.text })),
    { delimiter: ';' },
  );
}
