// A .NET assembly is a PE image whose CLI header data directory (index 14) is set.
const CLI_HEADER_DIRECTORY = 14;

export function isDotNetAssembly(bytes: Uint8Array): boolean {
  if (bytes.length < 0x40 || bytes[0] !== 0x4d || bytes[1] !== 0x5a) return false;
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const pe = view.getUint32(0x3c, true);
  if (pe + 24 + 2 > bytes.length || view.getUint32(pe, false) !== 0x50450000) return false;

  const optional = pe + 24;
  const magic = view.getUint16(optional, true);
  const pe32Plus = magic === 0x20b;
  if (!pe32Plus && magic !== 0x10b) return false;

  const countAt = optional + (pe32Plus ? 108 : 92);
  const directories = optional + (pe32Plus ? 112 : 96);
  const entry = directories + CLI_HEADER_DIRECTORY * 8;
  if (entry + 8 > bytes.length || countAt + 4 > bytes.length) return false;
  if (view.getUint32(countAt, true) <= CLI_HEADER_DIRECTORY) return false;
  return view.getUint32(entry, true) !== 0 && view.getUint32(entry + 4, true) !== 0;
}
