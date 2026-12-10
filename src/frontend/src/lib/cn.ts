import clsx from 'clsx';
import type { ClassValue } from 'clsx';

// No twMerge; Tailwind utilities rarely conflict here.
export function cn(...inputs: ClassValue[]): string {
  return clsx(inputs);
}
