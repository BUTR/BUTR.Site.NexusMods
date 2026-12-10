import cronstrue from 'cronstrue';

/**
 * Humanizes the Quartz cron expressions the backend emits (see QuartzConfigurationExtensions.cs).
 * cronstrue understands Quartz syntax (seconds field, `?`, `L`); this adds the trigger-only case
 * and a raw-string fallback so an unparseable expression never surfaces as an error string.
 */
export function humanizeCron(cron: string | null | undefined): string {
  if (!cron || cron === 'manual') return 'Runs only when triggered manually';
  try {
    return cronstrue.toString(cron, { use24HourTimeFormat: true });
  } catch {
    return cron;
  }
}
