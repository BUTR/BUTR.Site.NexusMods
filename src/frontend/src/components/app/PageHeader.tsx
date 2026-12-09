import type { ReactNode } from 'react';

export function PageHeader({
  title,
  subtitle,
  actions,
}: {
  title: string;
  subtitle?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <div className="flex items-start justify-between gap-4 px-6 pb-3 pt-5">
      <div>
        <h1 className="text-[22px] font-semibold leading-7 text-tx1">{title}</h1>
        {subtitle && <div className="mt-1 text-[13px] text-tx3">{subtitle}</div>}
      </div>
      {actions && <div className="flex items-center gap-2">{actions}</div>}
    </div>
  );
}
