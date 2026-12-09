import type { ExecutionStatus } from '@/features/quartz/api';

// Badge tint per execution status: Succeeded=green, Failed=red, Running=blue, Interrupted=amber.
export const STATUS_TOKEN: Record<ExecutionStatus, string> = {
  Succeeded: 'byowner',
  Failed: 'failed',
  Running: 'byapi',
  Interrupted: 'paused',
};

// "NexusModsModFileProcessorJob" becomes "NexusMods Mod File Processor Job".
export const prettify = (klass: string) => klass.replace(/([a-z0-9])([A-Z])/g, '$1 $2');
