import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react';
import { Check, ChevronDown } from 'lucide-react';
import { useAuth } from '@/lib/auth/AuthContext';
import { tenantName, TENANT_ICONS } from '@/lib/tenant';
import { TenantIcon } from './TenantIcon';
import { cn } from '@/lib/cn';

// The flyout is fixed-positioned; the sidebar's overflow-x-hidden would clip an absolute one.
export function TenantSwitcher({ collapsed }: { collapsed: boolean }) {
  const { profile, tenantId, setTenantId } = useAuth();
  const [open, setOpen] = useState(false);
  const [flyout, setFlyout] = useState({ top: 0, left: 0 });
  const triggerRef = useRef<HTMLButtonElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);
  const menuId = useId();

  const tenants = profile?.availableTenants?.map((t) => Number(t.tenantId)) ?? [tenantId];

  const close = (refocus: boolean) => {
    setOpen(false);
    if (refocus) triggerRef.current?.focus();
  };

  const choose = (id: number) => {
    setTenantId(id);
    close(true);
  };

  const toggle = () => {
    if (!open && collapsed && triggerRef.current) {
      const r = triggerRef.current.getBoundingClientRect();
      setFlyout({ top: r.top, left: r.right + 8 });
    }
    setOpen((v) => !v);
  };

  // Focus lands on the active game when the menu opens, as in a native select.
  useEffect(() => {
    if (!open) return;
    const items = menuRef.current?.querySelectorAll<HTMLElement>('[role="menuitemradio"]');
    const checked = menuRef.current?.querySelector<HTMLElement>('[aria-checked="true"]');
    (checked ?? items?.[0])?.focus();
  }, [open]);

  const onMenuKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    const items = Array.from(
      menuRef.current?.querySelectorAll<HTMLElement>('[role="menuitemradio"]') ?? [],
    );
    const index = items.indexOf(document.activeElement as HTMLElement);
    const focusAt = (i: number) => items[(i + items.length) % items.length]?.focus();
    if (e.key === 'ArrowDown') focusAt(index + 1);
    else if (e.key === 'ArrowUp') focusAt(index - 1);
    else if (e.key === 'Home') focusAt(0);
    else if (e.key === 'End') focusAt(items.length - 1);
    else if (e.key === 'Escape') close(true);
    else if (e.key === 'Tab') close(false);
    else return;
    if (e.key !== 'Tab') e.preventDefault();
  };

  const items = tenants.map((id) => (
    <button
      key={id}
      type="button"
      role="menuitemradio"
      aria-checked={id === tenantId}
      tabIndex={-1}
      onClick={() => choose(id)}
      className={cn(
        'flex w-full items-center gap-2 px-3 py-2 text-left text-[13px] transition-colors hover:bg-side-hover focus-visible:bg-side-hover focus-visible:outline-none',
        id === tenantId ? 'text-side-active' : 'text-side-strong',
      )}
    >
      <TenantIcon id={id} size={22} src={TENANT_ICONS[id]} decorative />
      <span className="min-w-0 flex-1 truncate">{tenantName(id)}</span>
      {id === tenantId && <Check aria-hidden />}
    </button>
  ));

  // Full-screen catcher so a click anywhere else closes the menu.
  const backdrop = open && (
    <button
      type="button"
      aria-hidden
      tabIndex={-1}
      className="fixed inset-0 z-30 cursor-default"
      onClick={() => close(false)}
    />
  );

  const menuChrome = 'overflow-hidden rounded-input border border-side-bd bg-side-raised py-1';
  const menuShadow = { boxShadow: '0 10px 28px rgba(0,0,0,0.4)' };
  const menuProps = {
    ref: menuRef,
    id: menuId,
    role: 'menu',
    'aria-label': 'Games',
    onKeyDown: onMenuKeyDown,
  } as const;
  const triggerProps = {
    ref: triggerRef,
    type: 'button',
    onClick: toggle,
    'aria-haspopup': 'menu',
    'aria-expanded': open,
    'aria-controls': open ? menuId : undefined,
  } as const;

  if (collapsed) {
    return (
      <div className="my-2 flex justify-center">
        <button
          {...triggerProps}
          title={`${tenantName(tenantId)} — switch game`}
          aria-label={`Game: ${tenantName(tenantId)}. Switch game`}
          className="flex h-9 w-9 items-center justify-center rounded-input transition-colors hover:bg-side-hover"
        >
          <TenantIcon id={tenantId} size={34} src={TENANT_ICONS[tenantId]} decorative />
        </button>
        {backdrop}
        {open && (
          <div
            {...menuProps}
            className={cn('fixed z-40 w-56', menuChrome)}
            style={{ top: flyout.top, left: flyout.left, ...menuShadow }}
          >
            {items}
          </div>
        )}
      </div>
    );
  }

  return (
    <div className="relative px-3 py-2">
      <button
        {...triggerProps}
        aria-label={`Game: ${tenantName(tenantId)}. Switch game`}
        title={tenantName(tenantId)}
        className="flex h-10 w-full items-center gap-2 rounded-input border border-side-bd bg-side-raised px-3 text-left text-[13px] text-side-strong transition-colors hover:border-[#3f444b]"
      >
        <TenantIcon id={tenantId} size={22} src={TENANT_ICONS[tenantId]} decorative />
        <span className="min-w-0 flex-1 truncate">{tenantName(tenantId)}</span>
        <ChevronDown aria-hidden className="text-side-muted" />
      </button>
      {backdrop}
      {open && (
        <div
          {...menuProps}
          className={cn('absolute left-3 right-3 z-40 mt-1', menuChrome)}
          style={menuShadow}
        >
          {items}
        </div>
      )}
    </div>
  );
}
