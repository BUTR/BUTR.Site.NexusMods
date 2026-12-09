import { createFileRoute } from '@tanstack/react-router';
import { ApiScreen } from '@/features/api/ApiScreen';

export const Route = createFileRoute('/_app/api')({
  component: ApiScreen,
});
