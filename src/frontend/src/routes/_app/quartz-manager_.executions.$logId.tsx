import { createFileRoute } from '@tanstack/react-router';
import { ExecutionScreen } from '@/features/quartz/ExecutionScreen';

// Not nested under /quartz-manager: the execution page replaces the list rather than rendering inside it.
export const Route = createFileRoute('/_app/quartz-manager_/executions/$logId')({
  component: ExecutionScreen,
});
