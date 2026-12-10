import { TENANTS } from '@/lib/tenant';

// Falls back to a colored monogram badge when no icon src is given, so the tenant stays legible in
// the collapsed sidebar.
export function TenantIcon({
  id,
  size = 34,
  src,
  decorative = false,
}: {
  id: number;
  size?: number;
  src?: string;
  /** Set when the tenant name is already written next to the icon, so it is not read twice. */
  decorative?: boolean;
}) {
  const meta = TENANTS[id];
  const name = decorative ? undefined : (meta?.name ?? `Tenant ${id}`);

  if (src) {
    return (
      <img
        src={src}
        alt={name ?? ''}
        width={size}
        height={size}
        // A ~23% radius matches the monogram badge's rx=8 on a 34px box.
        className="shrink-0 rounded-[23%] object-contain"
      />
    );
  }

  const abbr = meta?.abbr ?? '?';
  const color = meta?.color ?? '#5a5f66';
  // Two-letter labels are shrunk to stay inside the badge.
  const fontSize = abbr.length > 1 ? size * 0.42 : size * 0.56;

  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 34 34"
      role={name ? 'img' : undefined}
      aria-label={name}
      aria-hidden={name ? undefined : true}
      className="shrink-0"
    >
      <rect x="0" y="0" width="34" height="34" rx="8" fill={color} />
      <text
        x="17"
        y="17"
        textAnchor="middle"
        dominantBaseline="central"
        fontSize={(fontSize / size) * 34}
        fontWeight="700"
        fontFamily="system-ui, sans-serif"
        fill="#ffffff"
        letterSpacing="-0.5"
      >
        {abbr}
      </text>
    </svg>
  );
}
