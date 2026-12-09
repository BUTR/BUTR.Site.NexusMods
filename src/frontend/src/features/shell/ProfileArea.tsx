import { Link } from '@tanstack/react-router';
import { LogIn, Power, Settings } from 'lucide-react';
import { useAuth } from '@/lib/auth/AuthContext';
import { roleLabel } from '@/lib/auth/roles';
import { publicUrl } from '@/lib/publicUrl';

const DEFAULT_AVATAR = publicUrl('providers/default_profile.webp');

export function ProfileArea({ collapsed }: { collapsed: boolean }) {
  const { status, profile, role, logout } = useAuth();

  if (status !== 'authenticated' || !profile) {
    return (
      <div className="border-t border-side-divider p-3">
        <Link
          to="/login"
          title={collapsed ? 'Sign in' : undefined}
          aria-label={collapsed ? 'Sign in' : undefined}
          className="flex h-8 items-center justify-center gap-2 rounded-input bg-gold px-3 text-[13px] font-medium text-gold-on no-underline transition-[filter] hover:no-underline hover:brightness-95"
        >
          {collapsed ? <LogIn /> : 'Sign in'}
        </Link>
      </div>
    );
  }

  const avatar = profile.avatarUrl ?? DEFAULT_AVATAR;

  if (collapsed) {
    return (
      <div className="border-t border-side-divider p-3">
        <Link to="/profile" title={profile.name}>
          <img src={avatar} alt={profile.name} className="mx-auto h-8 w-8 rounded-full" />
        </Link>
      </div>
    );
  }

  return (
    <div className="flex items-center gap-3 border-t border-side-divider py-3 pl-4 pr-3">
      <Link to="/profile" className="shrink-0">
        <img src={avatar} alt={profile.name} className="h-8 w-8 rounded-full" />
      </Link>
      <Link to="/profile" className="min-w-0 flex-1 no-underline hover:no-underline">
        <div className="truncate text-[13px] font-medium text-side-heading">{profile.name}</div>
        <div className="truncate text-[12px] text-side-muted">{roleLabel(role)}</div>
      </Link>
      <Link
        to="/settings"
        title="Settings"
        aria-label="Settings"
        className="flex h-7 w-7 items-center justify-center rounded-input text-side-muted no-underline transition-colors hover:bg-side-hover hover:text-side-active hover:no-underline"
      >
        <Settings />
      </Link>
      <button
        type="button"
        onClick={logout}
        title="Log out"
        aria-label="Log out"
        className="flex h-7 w-7 items-center justify-center rounded-input bg-transparent text-side-muted transition-colors hover:bg-side-hover hover:text-[#e08573]"
      >
        <Power />
      </button>
    </div>
  );
}
