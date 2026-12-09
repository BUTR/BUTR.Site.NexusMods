import { createFileRoute } from '@tanstack/react-router';
import { IntegrationCallbackScreen } from '@/features/integrations/IntegrationCallbackScreen';

export const Route = createFileRoute('/steam-openid-callback')({
  component: () => <IntegrationCallbackScreen provider="Steam" />,
});
