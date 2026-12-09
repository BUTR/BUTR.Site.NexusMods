import { createFileRoute } from '@tanstack/react-router';
import { ExposedModsScreen } from '@/features/exposedMods/ExposedModsScreen';

export const Route = createFileRoute('/_app/exposed-mods')({
  component: ExposedModsScreen,
});
