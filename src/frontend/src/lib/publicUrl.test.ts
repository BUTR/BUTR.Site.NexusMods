import { describe, expect, it } from 'vitest';
import { publicUrl } from './publicUrl';

describe('publicUrl', () => {
  it('keeps root-served paths unchanged', () => {
    expect(publicUrl('/favicon.svg', '/')).toBe('/favicon.svg');
    expect(publicUrl('games/bannerlord.webp', '/')).toBe('/games/bannerlord.webp');
  });

  it('prefixes the sub-path base', () => {
    expect(publicUrl('/favicon.svg', '/BUTR.Site.NexusMods/')).toBe(
      '/BUTR.Site.NexusMods/favicon.svg',
    );
    expect(publicUrl('providers/default_profile.webp', '/BUTR.Site.NexusMods')).toBe(
      '/BUTR.Site.NexusMods/providers/default_profile.webp',
    );
  });

  it('defaults to the build base', () => {
    expect(publicUrl('/favicon.svg')).toBe(`${import.meta.env.BASE_URL}favicon.svg`);
  });
});
