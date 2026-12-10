export function Spinner({ label }: { label?: string }) {
  return (
    <div className="flex items-center gap-2 text-tx3">
      <span
        className="inline-block h-4 w-4 animate-spin rounded-full border-2 border-bd3 border-t-gold"
        aria-hidden
      />
      {label && <span className="text-sm">{label}</span>}
    </div>
  );
}
