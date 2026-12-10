import { STORAGE_KEYS, readJson, writeJson } from '@/lib/storage';

// Shared page-size defaults read by every grid.
export interface SettingsShape {
  defaultPageSize: number;
  crashReportsPageSize: number;
}

const SETTINGS_DEFAULTS: SettingsShape = {
  defaultPageSize: 25,
  crashReportsPageSize: 25,
};

export function readSettings(): SettingsShape {
  const parsed = readJson<Partial<SettingsShape>>(STORAGE_KEYS.settings);
  if (!parsed) return SETTINGS_DEFAULTS;
  return {
    defaultPageSize: parsed.defaultPageSize ?? SETTINGS_DEFAULTS.defaultPageSize,
    crashReportsPageSize: parsed.crashReportsPageSize ?? SETTINGS_DEFAULTS.crashReportsPageSize,
  };
}

export function writeSettings(settings: SettingsShape): void {
  writeJson(STORAGE_KEYS.settings, settings);
}
