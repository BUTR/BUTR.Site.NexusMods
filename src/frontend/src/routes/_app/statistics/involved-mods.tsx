import { createFileRoute } from '@tanstack/react-router';
import { InvolvedModsScreen } from '@/features/statistics/InvolvedModsScreen';

export const Route = createFileRoute('/_app/statistics/involved-mods')({
  component: InvolvedModsScreen,
});
