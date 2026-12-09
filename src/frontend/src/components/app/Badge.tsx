import type { ReactNode } from 'react';
import { cn } from '@/lib/cn';
import {
  badgeStyle,
  STATUS_TOKENS,
  FP_STATUS_TOKENS,
  PROVIDER_TOKENS,
  LINKTYPE_TOKENS,
  PROVENANCE_TOKENS,
} from './badgeTokens';

interface BadgeProps {
  tokenKey: string;
  children: ReactNode;
  className?: string;
  mono?: boolean;
}

export function Badge({ tokenKey, children, className, mono }: BadgeProps) {
  return (
    <span
      style={badgeStyle(tokenKey)}
      className={cn(
        'inline-flex items-center whitespace-nowrap rounded-pill px-2 py-1 text-[12px] font-medium leading-none',
        mono && 'font-mono',
        className,
      )}
    >
      {children}
    </span>
  );
}

export function StatusBadge({ status }: { status: string }) {
  const token = STATUS_TOKENS[status] ?? FP_STATUS_TOKENS[status] ?? STATUS_TOKENS.New;
  return <Badge tokenKey={token.key}>{token.label}</Badge>;
}

export function ProviderBadge({ provider }: { provider: string }) {
  const token = PROVIDER_TOKENS[provider];
  return <Badge tokenKey={token?.key ?? 'site'}>{token?.label ?? provider}</Badge>;
}

export function LinkTypeBadge({ linkType }: { linkType: string }) {
  const token = LINKTYPE_TOKENS[linkType];
  return <Badge tokenKey={token?.key ?? 'bysystem'}>{token?.label ?? linkType}</Badge>;
}

export function ProvenanceBadge({ provenance }: { provenance: string }) {
  const token = PROVENANCE_TOKENS[provenance] ?? PROVENANCE_TOKENS.Pending;
  return <Badge tokenKey={token.key}>{token.label}</Badge>;
}
