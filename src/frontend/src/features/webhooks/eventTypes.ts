// Mirrors Application/Eventing/KnownEventTypes.cs. An empty selection means every type, including
// future ones.
export const KNOWN_EVENT_TYPES: { value: string; label: string; description: string }[] = [
  {
    value: 'crash_report.created',
    label: 'Crash report created',
    description: 'Every newly ingested crash report (may repeat a known fingerprint).',
  },
  {
    value: 'crash_report.fingerprint.new',
    label: 'New crash fingerprint',
    description: 'The first time a crash signature is seen — a brand-new issue.',
  },
];

import { DeliveryStatus } from '@/api/generated/model/deliveryStatus';

// Display labels keyed by the generated DeliveryStatus enum (no hand-maintained value set).
export const DELIVERY_STATUS_LABEL: Record<DeliveryStatus, string> = {
  [DeliveryStatus.Pending]: 'Pending',
  [DeliveryStatus.Sent]: 'Succeeded',
  [DeliveryStatus.Dead]: 'Dead',
};
