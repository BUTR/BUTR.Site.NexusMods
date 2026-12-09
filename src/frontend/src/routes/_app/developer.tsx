import { createFileRoute } from '@tanstack/react-router';
import { DeveloperGuideScreen } from '@/features/developer/DeveloperGuideScreen';

export const Route = createFileRoute('/_app/developer')({
  component: DeveloperGuideScreen,
});
