import { Link } from '@tanstack/react-router';
import { ChevronsLeft, ChevronsRight } from 'lucide-react';
import { useAuth } from '@/lib/auth/AuthContext';
import { visibleSections } from './nav';
import { TenantSwitcher } from './TenantSwitcher';
import { ProfileArea } from './ProfileArea';
import { ThemeToggle } from './ThemeToggle';
import { cn } from '@/lib/cn';
import { publicUrl } from '@/lib/publicUrl';

interface SidebarProps {
  collapsed: boolean;
  onToggle: () => void;
  /** Floats over the content (narrow screens) instead of taking layout width. */
  overlay?: boolean;
}

const toggleClass =
  'flex h-7 w-7 items-center justify-center rounded-input bg-transparent text-side-muted transition-colors hover:bg-side-hover hover:text-side-active';

export function Sidebar({ collapsed, onToggle, overlay = false }: SidebarProps) {
  const { role, status } = useAuth();
  const sections = visibleSections(role, status === 'authenticated');

  return (
    <nav
      aria-label="Main"
      className={cn(
        'flex shrink-0 flex-col overflow-y-auto overflow-x-hidden bg-side-bg text-side-tx transition-[width] duration-[180ms] ease-out-quart',
        overlay && 'fixed inset-y-0 left-0 z-40 shadow-pop',
      )}
      style={{ width: collapsed ? 64 : 240 }}
    >
      {/* Collapsed: favicon and toggle stack vertically, centered on the nav icon column. */}
      {collapsed ? (
        <div className="flex flex-col items-center gap-1 px-0 pb-2 pt-4">
          <Link to="/" title="BUTR — home" aria-label="BUTR home" className="shrink-0">
            <img src={publicUrl('favicon.svg')} alt="BUTR" className="h-8 w-8" />
          </Link>
          <button
            type="button"
            onClick={onToggle}
            title="Expand sidebar"
            aria-label="Expand sidebar"
            className={toggleClass}
          >
            <ChevronsRight />
          </button>
        </div>
      ) : (
        <div className="flex items-center gap-3 pb-2 pl-4 pr-3 pt-4">
          <Link
            to="/"
            title="BUTR — home"
            className="flex min-w-0 flex-1 items-center gap-3 no-underline hover:no-underline"
          >
            <img src={publicUrl('favicon.svg')} alt="BUTR" className="h-8 w-8 shrink-0" />
            <div className="min-w-0 flex-1">
              <div className="text-[14px] font-semibold leading-5 text-side-heading">BUTR</div>
              <div className="whitespace-nowrap text-[12px] leading-4 text-side-muted">
                Mod Author Tools
              </div>
            </div>
          </Link>
          <button
            type="button"
            onClick={onToggle}
            title="Collapse sidebar"
            aria-label="Collapse sidebar"
            className={toggleClass}
          >
            <ChevronsLeft />
          </button>
        </div>
      )}

      <TenantSwitcher collapsed={collapsed} />

      <div className="flex-1 pb-2">
        {sections.map((section, si) => (
          <div key={section.title ?? si}>
            {section.title &&
              (collapsed ? (
                <div className="mx-auto my-3 h-px w-6 bg-side-divider" />
              ) : (
                <div className="px-5 pb-2 pt-6 text-[12px] font-medium leading-4 text-side-muted">
                  {section.title}
                </div>
              ))}
            <div className="flex flex-col gap-0.5 px-2">
              {section.items.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  title={collapsed ? item.label : undefined}
                  className={cn(
                    'flex h-8 items-center gap-3 rounded-input px-3 text-[13px] no-underline transition-colors hover:bg-side-hover hover:no-underline',
                    collapsed && 'justify-center px-0',
                  )}
                  activeProps={{
                    className:
                      'bg-side-active-bg font-medium text-side-active shadow-[inset_0_0_0_1px_rgba(217,201,141,0.12)]',
                  }}
                  inactiveProps={{ className: 'text-side-tx hover:text-side-strong' }}
                >
                  <item.icon />
                  {!collapsed && <span className="truncate">{item.label}</span>}
                </Link>
              ))}
            </div>
          </div>
        ))}
      </div>

      {!collapsed && (
        <div className="flex flex-col gap-1 px-5 pb-3 pt-3 text-[12px] text-side-muted">
          <div className="flex items-center gap-3">
            <Link to="/api" className="text-side-muted no-underline hover:text-side-active">
              API
            </Link>
            <Link to="/developer" className="text-side-muted no-underline hover:text-side-active">
              Developer
            </Link>
            <Link to="/about" className="text-side-muted no-underline hover:text-side-active">
              About
            </Link>
            <ThemeToggle />
          </div>
          <span className="whitespace-nowrap">© 2022–2026 BUTR</span>
        </div>
      )}

      <ProfileArea collapsed={collapsed} />
    </nav>
  );
}
