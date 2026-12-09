import { createFileRoute } from '@tanstack/react-router';
import { ModsScreen } from '@/features/mods/ModsScreen';

export const Route = createFileRoute('/_app/mods')({
  component: ModsScreen,
});
