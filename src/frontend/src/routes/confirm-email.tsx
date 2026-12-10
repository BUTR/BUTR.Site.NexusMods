import { createFileRoute } from '@tanstack/react-router';
import { ConfirmEmailScreen } from '@/features/auth/ConfirmEmailScreen';

interface ConfirmEmailSearch {
  token?: string;
}

export const Route = createFileRoute('/confirm-email')({
  validateSearch: (search: Record<string, unknown>): ConfirmEmailSearch => ({
    token: typeof search.token === 'string' ? search.token : undefined,
  }),
  component: ConfirmEmailScreen,
});
