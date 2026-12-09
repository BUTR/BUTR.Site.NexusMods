import { useRef, useState } from 'react';
import { cn } from '@/lib/cn';

export function DropZone({
  accept,
  multiple = true,
  hint,
  onFiles,
}: {
  accept?: string;
  multiple?: boolean;
  hint: string;
  onFiles: (files: File[]) => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [over, setOver] = useState(false);

  const emit = (list: FileList | null) => {
    if (list && list.length) onFiles(Array.from(list));
  };

  return (
    <div
      onDragOver={(e) => {
        e.preventDefault();
        setOver(true);
      }}
      onDragLeave={() => setOver(false)}
      onDrop={(e) => {
        e.preventDefault();
        setOver(false);
        emit(e.dataTransfer.files);
      }}
      onClick={() => inputRef.current?.click()}
      className={cn(
        'flex cursor-pointer flex-col items-center justify-center gap-2 rounded-card border-2 border-dashed px-6 py-10 text-center transition-colors',
        over ? 'border-gold bg-goldbg' : 'border-bd3 bg-sf',
      )}
    >
      <div className="text-[13px] text-tx3">{hint}</div>
      <div className="text-[12px] text-tx4">or click to browse</div>
      <input
        ref={inputRef}
        type="file"
        accept={accept}
        multiple={multiple}
        className="hidden"
        onChange={(e) => emit(e.target.files)}
      />
    </div>
  );
}
