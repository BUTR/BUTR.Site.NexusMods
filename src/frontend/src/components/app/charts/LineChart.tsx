import { useLayoutEffect, useRef, useState, type MouseEvent as ReactMouseEvent } from 'react';

export interface LineSeries {
  label: string;
  color: string;
  /** `null` is a gap: the line skips to the next value instead of dropping to 0. */
  points: (number | null)[];
  /** Y-axis that scales this series; defaults to 'left'. */
  axis?: 'left' | 'right';
}

/** Vertical annotation line at an x index, e.g. a game or mod release. */
export interface ChartMarker {
  index: number;
  label: string;
  /** Line and label color; defaults to gold. */
  color?: string;
}

// Rounds up to 1, 2 or 5 times a power of ten so axis ticks land on readable numbers.
function niceMax(v: number): number {
  if (v <= 0) return 1;
  const pow = 10 ** Math.floor(Math.log10(v));
  const n = v / pow;
  const nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10;
  return nice * pow;
}

function fmtTick(v: number): string {
  if (v >= 1_000_000) return `${+(v / 1_000_000).toFixed(1)}M`;
  if (v >= 1_000) return `${+(v / 1_000).toFixed(1)}k`;
  return String(+v.toFixed(1));
}

// Multi-series SVG line chart with dual y-axes: series with axis 'right' get their own scale and
// tick column, so small counts stay readable next to large ones.
export function LineChart({
  series,
  xLabels,
  width,
  height = 240,
  yMax,
  showAllXLabels = false,
  markers,
}: {
  series: LineSeries[];
  xLabels: string[];
  /** Fixed width in px; omit to fill the container. */
  width?: number;
  height?: number;
  /** Shared max for left-axis series, e.g. 100 for percentages; the right axis auto-scales. */
  yMax?: number;
  /** Render every x label rotated instead of thinning to about six; for dense categorical axes. */
  showAllXLabels?: boolean;
  /** Vertical annotation lines, also listed in the hover tooltip. */
  markers?: ChartMarker[];
}) {
  // Without an explicit width the chart follows the container width; height stays fixed.
  const containerRef = useRef<HTMLDivElement>(null);
  const [measured, setMeasured] = useState(640);
  useLayoutEffect(() => {
    if (width != null) return;
    const el = containerRef.current;
    if (!el || typeof ResizeObserver === 'undefined') return;
    const update = () => {
      const cw = el.clientWidth;
      if (cw > 0) setMeasured(cw);
    };
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    return () => ro.disconnect();
  }, [width]);
  const w = width ?? measured;

  const [hover, setHover] = useState<number | null>(null);

  const hasRight = series.some((s) => s.axis === 'right');

  const padL = 44;
  const padR = hasRight ? 44 : 16;
  const padT = 16;
  const padB = 28;
  // Extra SVG height below the plot for rotated labels.
  const labelPad = showAllXLabels ? 68 : 0;
  const plotW = w - padL - padR;
  const plotH = height - padT - padB;
  const svgHeight = height + labelPad;

  const nums = (arr: LineSeries[]) =>
    arr.flatMap((s) => s.points).filter((v): v is number => v != null);
  const leftMax = yMax ?? niceMax(Math.max(1, ...nums(series.filter((s) => s.axis !== 'right'))));
  const rightMax = niceMax(Math.max(1, ...nums(series.filter((s) => s.axis === 'right'))));

  const xAt = (i: number, n: number) => padL + (n <= 1 ? 0 : (i / (n - 1)) * plotW);
  const yAt = (v: number, max: number) => padT + plotH - (v / (max || 1)) * plotH;
  const maxOf = (s: LineSeries) => (s.axis === 'right' ? rightMax : leftMax);

  const fractions = [0, 0.25, 0.5, 0.75, 1];

  const n = xLabels.length;
  // Nearest x index under the cursor; the viewBox may be CSS-scaled, so map through the rect.
  const onMove = (e: ReactMouseEvent<SVGSVGElement>) => {
    if (n === 0) return;
    const rect = e.currentTarget.getBoundingClientRect();
    const mx = ((e.clientX - rect.left) / (rect.width || 1)) * w;
    const rel = (mx - padL) / (plotW || 1);
    setHover(Math.max(0, Math.min(n - 1, Math.round(rel * (n - 1)))));
  };
  const hi = hover != null && hover < n ? hover : null;
  const fmtVal = (v: number) => (Number.isInteger(v) ? v.toLocaleString() : v.toFixed(1));

  return (
    <div ref={containerRef} className="relative w-full">
      <svg
        width={w}
        height={svgHeight}
        viewBox={`0 0 ${w} ${svgHeight}`}
        className="max-w-full"
        onMouseMove={onMove}
        onMouseLeave={() => setHover(null)}
      >
        {fractions.map((f) => (
          <g key={f}>
            <line
              x1={padL}
              x2={w - padR}
              y1={padT + plotH * f}
              y2={padT + plotH * f}
              stroke="var(--bd2)"
              strokeWidth={1}
            />
            <text
              x={padL - 6}
              y={padT + plotH * f + 3}
              textAnchor="end"
              className="fill-tx4"
              style={{ fontSize: 10 }}
            >
              {fmtTick(leftMax * (1 - f))}
            </text>
            {hasRight && (
              <text
                x={w - padR + 6}
                y={padT + plotH * f + 3}
                textAnchor="start"
                className="fill-tx4"
                style={{ fontSize: 10 }}
              >
                {fmtTick(rightMax * (1 - f))}
              </text>
            )}
          </g>
        ))}
        {markers?.map((m) => {
          if (m.index < 0 || m.index >= n) return null;
          const x = xAt(m.index, n);
          return (
            <g key={`${m.index}-${m.label}`} pointerEvents="none">
              <line
                x1={x}
                x2={x}
                y1={padT}
                y2={padT + plotH}
                stroke={m.color ?? 'var(--gold)'}
                strokeWidth={1}
                strokeDasharray="4 3"
              />
              <text
                x={x + 3}
                y={padT + 4}
                transform={`rotate(90, ${x + 3}, ${padT + 4})`}
                textAnchor="start"
                style={{ fontSize: 9, fill: m.color ?? 'var(--gold-tx)' }}
              >
                {m.label}
              </text>
            </g>
          );
        })}
        {series.map((s) => {
          const max = s.axis === 'right' ? rightMax : leftMax;
          const n = s.points.length;
          // Nulls are skipped, so the line connects straight to the next real value.
          let d = '';
          let pen = 'M';
          let count = 0;
          let solo: { x: number; y: number } | null = null;
          s.points.forEach((v, i) => {
            if (v == null) return;
            const x = xAt(i, n);
            const y = yAt(v, max);
            d += `${pen} ${x} ${y} `;
            pen = 'L';
            count += 1;
            solo = { x, y };
          });
          // A single-value series has no segment, so its lone point is drawn as a dot.
          const dots: { x: number; y: number }[] = count === 1 && solo ? [solo] : [];
          return (
            <g key={s.label}>
              {d && <path d={d} fill="none" stroke={s.color} strokeWidth={2} />}
              {dots.map((p, di) => (
                <circle key={di} cx={p.x} cy={p.y} r={2.5} fill={s.color} />
              ))}
            </g>
          );
        })}
        {xLabels.map((label, i) => {
          const x = xAt(i, xLabels.length);
          if (showAllXLabels) {
            const y = padT + plotH + 6;
            return (
              <text
                key={i}
                x={x}
                y={y}
                textAnchor="start"
                transform={`rotate(90, ${x}, ${y})`}
                className="fill-tx4"
                style={{ fontSize: 9 }}
              >
                {label}
              </text>
            );
          }
          const step = Math.ceil(xLabels.length / 6);
          if (i % step !== 0 && i !== xLabels.length - 1) return null;
          return (
            <text
              key={i}
              x={x}
              y={height - 8}
              textAnchor="middle"
              className="fill-tx4"
              style={{ fontSize: 10 }}
            >
              {label}
            </text>
          );
        })}
        {hi != null && (
          <g pointerEvents="none">
            <line
              x1={xAt(hi, n)}
              x2={xAt(hi, n)}
              y1={padT}
              y2={padT + plotH}
              stroke="var(--bd3)"
              strokeDasharray="3 3"
            />
            {series.map((s) => {
              const v = s.points[hi];
              if (v == null) return null;
              return (
                <circle
                  key={s.label}
                  cx={xAt(hi, n)}
                  cy={yAt(v, maxOf(s))}
                  r={3.5}
                  fill={s.color}
                  stroke="var(--sf)"
                  strokeWidth={1.5}
                />
              );
            })}
          </g>
        )}
      </svg>
      {hi != null && (
        <div
          className="pointer-events-none absolute top-2 z-10 rounded-input border border-bd2 bg-sf px-2.5 py-1.5 text-[12px] shadow-pop"
          style={{
            left: `${(xAt(hi, n) / w) * 100}%`,
            transform: xAt(hi, n) > w / 2 ? 'translateX(calc(-100% - 8px))' : 'translateX(8px)',
          }}
        >
          <div className="mb-1 font-medium text-tx2">{xLabels[hi]}</div>
          {markers
            ?.filter((m) => m.index === hi)
            .map((m) => (
              <div key={m.label} className="mb-1" style={{ color: m.color ?? 'var(--gold-tx)' }}>
                {m.label}
              </div>
            ))}
          <div className="flex flex-col gap-0.5">
            {series.map((s) => {
              const v = s.points[hi];
              return (
                <div key={s.label} className="flex items-center gap-1.5 whitespace-nowrap">
                  <span className="h-2 w-2 shrink-0 rounded-full" style={{ background: s.color }} />
                  <span className="text-tx3">{s.label}</span>
                  <span className="ml-auto font-mono text-tx1">{v == null ? '—' : fmtVal(v)}</span>
                </div>
              );
            })}
          </div>
        </div>
      )}
    </div>
  );
}
