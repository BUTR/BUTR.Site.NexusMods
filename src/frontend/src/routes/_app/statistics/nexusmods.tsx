import { createFileRoute } from '@tanstack/react-router';
import { NexusModsActivityScreen } from '@/features/statistics/NexusModsActivityScreen';

export const Route = createFileRoute('/_app/statistics/nexusmods')({
  component: NexusModsActivityScreen,
});
