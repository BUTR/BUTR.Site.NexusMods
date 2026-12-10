import { createFileRoute } from '@tanstack/react-router';
import { LinkedRoleScreen } from '@/features/integrations/LinkedRoleScreen';

export const Route = createFileRoute('/gog-linked-role')({
  component: () => <LinkedRoleScreen provider="GOG" />,
});
