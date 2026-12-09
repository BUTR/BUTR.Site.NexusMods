import { createFileRoute } from '@tanstack/react-router';
import { LinkedRoleScreen } from '@/features/integrations/LinkedRoleScreen';

export const Route = createFileRoute('/discord-linked-role')({
  component: () => <LinkedRoleScreen provider="Discord" />,
});
