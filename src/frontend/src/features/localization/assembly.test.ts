import { describe, expect, it } from 'vitest';
import { isDotNetAssembly } from './assembly';

function peImage({ pe32Plus = false, cli = true } = {}): Uint8Array {
  const bytes = new Uint8Array(512);
  const view = new DataView(bytes.buffer);
  bytes[0] = 0x4d;
  bytes[1] = 0x5a;
  const pe = 0x80;
  view.setUint32(0x3c, pe, true);
  view.setUint32(pe, 0x50450000, false);
  const optional = pe + 24;
  view.setUint16(optional, pe32Plus ? 0x20b : 0x10b, true);
  view.setUint32(optional + (pe32Plus ? 108 : 92), 16, true);
  const cliEntry = optional + (pe32Plus ? 112 : 96) + 14 * 8;
  if (cli) {
    view.setUint32(cliEntry, 0x2008, true);
    view.setUint32(cliEntry + 4, 0x48, true);
  }
  return bytes;
}

describe('isDotNetAssembly', () => {
  it('accepts PE32 and PE32+ images with a CLI header', () => {
    expect(isDotNetAssembly(peImage())).toBe(true);
    expect(isDotNetAssembly(peImage({ pe32Plus: true }))).toBe(true);
  });

  it('rejects a native PE without a CLI header', () => {
    expect(isDotNetAssembly(peImage({ cli: false }))).toBe(false);
  });

  it('rejects non-PE and truncated files', () => {
    expect(
      isDotNetAssembly(new TextEncoder().encode('just some text, not a dll at all......')),
    ).toBe(false);
    expect(isDotNetAssembly(new Uint8Array())).toBe(false);
    expect(isDotNetAssembly(peImage().slice(0, 100))).toBe(false);
  });
});
