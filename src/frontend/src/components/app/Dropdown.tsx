import { useRef, useState, type ReactNode } from 'react';
import { useDismiss } from './useDismiss';
import { cn } from '@/lib/cn';

interface MenuItem {
  label: ReactNode;
  onSelect: () => void;
  danger?: boolean;
  disabled?: boolean;
}

export function Dropdown({
  trigger,
  items,
  align = 'left',
  up = false,
  width = 200,
}: {
  trigger: (props: { open: boolean; toggle: () => void }) => ReactNode;
  items: MenuItem[];
  align?: 'left' | 'right';
  up?: boolean;
  width?: number;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);
  useDismiss(ref, open, () => setOpen(false));

  return (
    <div ref={ref} className="relative inline-block">
      {trigger({ open, toggle: () => setOpen((v) => !v) })}
      {open && (
        <div
          role="menu"
          style={{ width, boxShadow: 'var(--sh-pop)' }}
          className={cn(
            'absolute z-30 overflow-hidden rounded-input border border-bd1 bg-sf py-1',
            align === 'right' ? 'right-0' : 'left-0',
            up ? 'bottom-full mb-1' : 'top-full mt-1',
          )}
        >
          {items.map((item, i) => (
            <button
              key={i}
              type="button"
              role="menuitem"
              disabled={item.disabled}
              onClick={() => {
                item.onSelect();
                setOpen(false);
              }}
              className={cn(
                'block w-full px-3 py-1.5 text-left text-[13px] hover:bg-hl disabled:opacity-40',
                item.danger ? 'text-danger' : 'text-tx2',
              )}
            >
              {item.label}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
