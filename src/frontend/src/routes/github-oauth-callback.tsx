import { createFileRoute } from '@tanstack/react-router';
import { IntegrationCallbackScreen } from '@/features/integrations/IntegrationCallbackScreen';

export const Route = createFileRoute('/github-oauth-callback')({
  component: () => <IntegrationCallbackScreen provider="GitHub" />,
});
