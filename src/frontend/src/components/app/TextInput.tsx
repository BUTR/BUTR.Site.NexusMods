import type { InputHTMLAttributes } from 'react';
import { cn } from '@/lib/cn';

export function TextInput({
  className,
  mono,
  ...rest
}: InputHTMLAttributes<HTMLInputElement> & { mono?: boolean }) {
  return (
    <input
      className={cn(
        'rounded-input border border-bd3 bg-sf px-3 py-1.5 text-[13px] text-tx1 outline-none focus:border-gold',
        mono && 'font-mono',
        className,
      )}
      {...rest}
    />
  );
}
