import { useState } from 'react';
import { Moon, Sun, SunMoon, type LucideIcon } from 'lucide-react';
import { getStoredThemePreference, setThemePreference, type ThemePreference } from '@/lib/theme';

const ORDER: ThemePreference[] = ['light', 'dark', 'system'];
const ICON: Record<ThemePreference, LucideIcon> = { light: Sun, dark: Moon, system: SunMoon };
const LABEL: Record<ThemePreference, string> = { light: 'Light', dark: 'Dark', system: 'System' };

export function ThemeToggle() {
  const [pref, setPref] = useState<ThemePreference>(getStoredThemePreference);
  const next = ORDER[(ORDER.indexOf(pref) + 1) % ORDER.length];
  const cycle = () => {
    setThemePreference(next);
    setPref(next);
  };
  const title = `Theme: ${LABEL[pref]} — switch to ${LABEL[next]}`;
  const Icon = ICON[pref];
  return (
    <button
      type="button"
      onClick={cycle}
      title={title}
      aria-label={title}
      className="ml-auto flex h-6 w-6 cursor-pointer items-center justify-center rounded-input bg-transparent text-side-muted transition-colors hover:text-side-active"
    >
      <Icon size={14} />
    </button>
  );
}
