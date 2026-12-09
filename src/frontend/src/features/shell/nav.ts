import {
  Activity,
  Blocks,
  Bug,
  ChartPie,
  Clock,
  Copy,
  Languages,
  Link,
  Package,
  ScanSearch,
  UserCog,
  type LucideIcon,
} from 'lucide-react';
import { ROLES, isStaff, isAdmin, type RoleName } from '@/lib/auth/roles';

export interface NavItem {
  icon: LucideIcon;
  label: string;
  to: string;
  // Visibility given the caller's role for the active tenant and auth status.
  visible: (role: RoleName, authed: boolean) => boolean;
}

export interface NavSection {
  title?: string;
  items: NavItem[];
}

const authed = (_role: RoleName, isAuthed: boolean) => isAuthed;
const anyone = () => true;
const staffOnly = (role: RoleName) => isStaff(role);
const adminOnly = (role: RoleName) => isAdmin(role);

const NAV_SECTIONS: NavSection[] = [
  {
    items: [
      { icon: Bug, label: 'Crash Reports', to: '/crash-reports', visible: authed },
      { icon: Package, label: 'Mods', to: '/mods', visible: authed },
    ],
  },
  {
    title: 'Statistics',
    items: [
      {
        icon: ChartPie,
        label: 'Top Exception Types',
        to: '/statistics/exception-types',
        visible: authed,
      },
      { icon: Blocks, label: 'Involved Mods', to: '/statistics/involved-mods', visible: authed },
      {
        icon: Activity,
        label: 'Nexus Mods Activity',
        to: '/statistics/nexusmods',
        visible: authed,
      },
    ],
  },
  {
    title: 'Tools',
    items: [
      { icon: Languages, label: 'Localization', to: '/localization', visible: anyone },
      { icon: ScanSearch, label: 'Exposed Mods', to: '/exposed-mods', visible: authed },
      { icon: Copy, label: 'Distributed by Others', to: '/distributed-by-others', visible: authed },
    ],
  },
  {
    title: 'Moderation',
    items: [{ icon: Link, label: 'Link Manager', to: '/link-manager', visible: staffOnly }],
  },
  {
    title: 'Administration',
    items: [
      { icon: Clock, label: 'Quartz.NET Manager', to: '/quartz-manager', visible: adminOnly },
      { icon: UserCog, label: 'Role Manager', to: '/role-manager', visible: adminOnly },
    ],
  },
];

// Paths an anonymous user is allowed to open; anything else redirects to login.
export const ANON_PATHS = ['/localization', '/about', '/api', '/developer', '/login'];

/**
 * Whether a signed-in user may open `pathname`. Role-gated pages are gated by the same rule that
 * hides their nav entry; paths without a nav entry are not role-gated.
 */
export function routeAllowed(pathname: string, role: RoleName, isAuthed: boolean): boolean {
  const effectiveRole = isAuthed ? role : ROLES.anonymous;
  const item = NAV_SECTIONS.flatMap((s) => s.items).find(
    (i) => pathname === i.to || pathname.startsWith(`${i.to}/`),
  );
  return item ? item.visible(effectiveRole, isAuthed) : true;
}

export function visibleSections(role: RoleName, isAuthed: boolean): NavSection[] {
  const effectiveRole = isAuthed ? role : ROLES.anonymous;
  return NAV_SECTIONS.map((section) => ({
    ...section,
    items: section.items.filter((i) => i.visible(effectiveRole, isAuthed)),
  })).filter((section) => section.items.length > 0);
}
