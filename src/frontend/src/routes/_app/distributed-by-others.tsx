import { createFileRoute } from '@tanstack/react-router';
import { DistributedByOthersScreen } from '@/features/distributedByOthers/DistributedByOthersScreen';

export const Route = createFileRoute('/_app/distributed-by-others')({
  component: DistributedByOthersScreen,
});
