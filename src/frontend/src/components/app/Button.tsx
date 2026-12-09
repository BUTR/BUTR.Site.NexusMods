import type { ButtonHTMLAttributes, Ref } from 'react';
import { cn } from '@/lib/cn';

type Variant = 'primary' | 'secondary' | 'ghost' | 'danger' | 'dashed';

const VARIANTS: Record<Variant, string> = {
  primary: 'bg-gold text-gold-on hover:brightness-95 active:brightness-90',
  secondary: 'border border-bd3 bg-sf text-tx2 hover:bg-hl',
  ghost: 'text-tx3 hover:bg-hl',
  danger: 'text-danger hover:bg-danger-bg',
  dashed: 'border border-dashed border-bd3 text-tx3 hover:bg-hl',
};

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
  /** React 19 treats `ref` as an ordinary prop, so it is passed straight through. */
  ref?: Ref<HTMLButtonElement>;
}

export function Button({
  variant = 'secondary',
  className,
  type = 'button',
  ...rest
}: ButtonProps) {
  return (
    <button
      type={type}
      className={cn(
        'inline-flex h-8 items-center gap-1.5 whitespace-nowrap rounded-input px-3 text-[13px] font-medium transition-[color,background-color,border-color,filter] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gold disabled:cursor-not-allowed disabled:opacity-50',
        VARIANTS[variant],
        className,
      )}
      {...rest}
    />
  );
}
