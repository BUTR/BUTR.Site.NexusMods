export interface DonutSegment {
  label: string;
  value: number;
  color: string;
  onClick?: () => void;
}

export function DonutChart({
  segments,
  total,
  centerLabel = 'reports',
  size = 200,
  thickness = 28,
}: {
  segments: DonutSegment[];
  total: string | number;
  centerLabel?: string;
  size?: number;
  thickness?: number;
}) {
  const radius = (size - thickness) / 2;
  const cx = size / 2;
  const cy = size / 2;
  const circumference = 2 * Math.PI * radius;
  const sum = segments.reduce((a, s) => a + s.value, 0) || 1;

  const dashes = segments.map((seg) => (seg.value / sum) * circumference);
  const arcs = segments.map((seg, i) => {
    const dash = dashes[i];
    const offset = dashes.slice(0, i).reduce((a, d) => a + d, 0);
    return {
      seg,
      dasharray: `${dash} ${circumference - dash}`,
      dashoffset: -offset,
    };
  });

  return (
    <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`}>
      <g transform={`rotate(-90 ${cx} ${cy})`}>
        {arcs.map((arc, i) => (
          <circle
            key={i}
            cx={cx}
            cy={cy}
            r={radius}
            fill="none"
            stroke={arc.seg.color}
            strokeWidth={thickness}
            strokeDasharray={arc.dasharray}
            strokeDashoffset={arc.dashoffset}
            onClick={arc.seg.onClick}
            style={{ cursor: arc.seg.onClick ? 'pointer' : 'default' }}
          />
        ))}
      </g>
      <text
        x={cx}
        y={cy - 4}
        textAnchor="middle"
        className="fill-tx1"
        style={{ fontSize: 20, fontWeight: 700 }}
      >
        {total}
      </text>
      <text x={cx} y={cy + 16} textAnchor="middle" className="fill-tx3" style={{ fontSize: 11.5 }}>
        {centerLabel}
      </text>
    </svg>
  );
}
