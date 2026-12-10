import { describe, it, expect } from 'vitest';
import { humanizeCron } from './cron';

describe('humanizeCron', () => {
  it('describes the schedules the backend emits (via cronstrue, Quartz syntax)', () => {
    expect(humanizeCron('0 0 * * * ?')).toBe('Every hour'); // AtEveryHour
    expect(humanizeCron('0 0 0 ? * *')).toBe('At 00:00'); // AtEveryDay(0)
    expect(humanizeCron('0 0 3 ? * *')).toBe('At 03:00'); // AtEveryDay(3)
    expect(humanizeCron('0 0 0 ? * MON *')).toBe('At 00:00, only on Monday');
    expect(humanizeCron('0 0 0 L * ? *')).toBe('At 00:00, on the last day of the month');
    expect(humanizeCron('0 0/15 * * * ?')).toBe('Every 15 minutes');
  });

  it('describes manual / trigger-only jobs', () => {
    expect(humanizeCron('manual')).toBe('Runs only when triggered manually');
    expect(humanizeCron(null)).toBe('Runs only when triggered manually');
    expect(humanizeCron(undefined)).toBe('Runs only when triggered manually');
  });

  it('falls back to the raw expression when unparseable', () => {
    expect(humanizeCron('not a cron')).toBe('not a cron');
  });
});
