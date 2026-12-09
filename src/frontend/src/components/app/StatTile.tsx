import { cn } from '@/lib/cn';

type Tone = 'default' | 'gold' | 'green' | 'red';

const TONES: Record<Tone, string> = {
  default: 'text-tx1',
  gold: 'text-gold-tx',
  green: 'text-ok',
  red: 'text-danger',
};

export function StatTile({
  label,
  value,
  tone = 'default',
}: {
  label: string;
  value: string | number;
  tone?: Tone;
}) {
  return (
    <div className="rounded-card border border-bd1 bg-sf px-4 py-3">
      <div className="text-[12px] text-tx3">{label}</div>
      <div className={cn('mt-1 text-[20px] font-medium leading-7 tabular-nums', TONES[tone])}>
        {value}
      </div>
    </div>
  );
}
