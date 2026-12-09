import { useState } from 'react';
import { PageHeader } from '@/components/app/PageHeader';
import { Card, CardHeader, CardTitle, CardBody } from '@/components/app/Card';
import { Button } from '@/components/app/Button';
import { SegmentedControl } from '@/components/app/SegmentedControl';
import { useToast } from '@/components/app/toast';
import { getStoredThemePreference, setThemePreference, type ThemePreference } from '@/lib/theme';
import { readSettings, writeSettings, type SettingsShape } from '@/lib/settings';
import { NotificationsCard } from '@/features/notifications/NotificationsCard';
import { ApiKeysCard } from '@/features/apiKeys/ApiKeysCard';
import { WebhooksCard } from '@/features/webhooks/WebhooksCard';

const DEFAULT_PAGE_SIZES = [10, 25, 50];
const CRASH_PAGE_SIZES = [25, 10, 50, 100];

const selectClass =
  'rounded-input border border-bd3 bg-sf px-3 py-1.5 text-[13px] text-tx1 outline-none focus:border-gold';

export function SettingsScreen() {
  const toast = useToast();
  const [saved, setSaved] = useState<SettingsShape>(() => readSettings());
  const [draft, setDraft] = useState<SettingsShape>(saved);
  // Theme applies immediately rather than through the saved form.
  const [theme, setThemeState] = useState<ThemePreference>(getStoredThemePreference);

  const save = () => {
    writeSettings(draft);
    setSaved(draft);
    toast.show('Settings saved', 'success');
  };
  const cancel = () => setDraft(saved);

  return (
    <div className="pb-6">
      <PageHeader title="Settings" subtitle="Browser preferences and account notifications" />

      <div className="px-6 py-2">
        <Card className="max-w-[480px]">
          <CardHeader>
            <CardTitle>Appearance</CardTitle>
          </CardHeader>
          <CardBody>
            <label className="flex items-center justify-between gap-4">
              <span className="text-[13px] text-tx2">Theme</span>
              <SegmentedControl
                segments={[
                  { value: 'light', label: 'Light' },
                  { value: 'dark', label: 'Dark' },
                  { value: 'system', label: 'System' },
                ]}
                value={theme}
                onChange={(t) => {
                  setThemePreference(t);
                  setThemeState(t);
                }}
              />
            </label>
          </CardBody>
        </Card>
      </div>

      <div className="px-6 py-2">
        <Card className="max-w-[480px]">
          <CardHeader>
            <CardTitle>Page sizes</CardTitle>
          </CardHeader>
          <CardBody className="flex flex-col gap-4">
            <label className="flex items-center justify-between gap-4">
              <span className="text-[13px] text-tx2">Default page size</span>
              <select
                className={selectClass}
                value={draft.defaultPageSize}
                onChange={(e) =>
                  setDraft((d) => ({
                    ...d,
                    defaultPageSize: Number(e.target.value),
                  }))
                }
              >
                {DEFAULT_PAGE_SIZES.map((n) => (
                  <option key={n} value={n}>
                    {n}
                  </option>
                ))}
              </select>
            </label>

            <label className="flex items-center justify-between gap-4">
              <span className="text-[13px] text-tx2">Crash reports page size</span>
              <select
                className={selectClass}
                value={draft.crashReportsPageSize}
                onChange={(e) =>
                  setDraft((d) => ({
                    ...d,
                    crashReportsPageSize: Number(e.target.value),
                  }))
                }
              >
                {CRASH_PAGE_SIZES.map((n) => (
                  <option key={n} value={n}>
                    {n}
                  </option>
                ))}
              </select>
            </label>

            <div className="flex items-center justify-end gap-2 pt-1">
              <Button onClick={cancel}>Cancel</Button>
              <Button variant="primary" onClick={save}>
                Save
              </Button>
            </div>
          </CardBody>
        </Card>
      </div>

      <div className="px-6 py-2">
        <NotificationsCard />
      </div>

      <div className="px-6 py-2">
        <ApiKeysCard />
      </div>

      <div className="px-6 py-2">
        <WebhooksCard />
      </div>
    </div>
  );
}
