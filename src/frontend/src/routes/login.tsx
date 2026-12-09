import { createFileRoute } from '@tanstack/react-router';
import { LoginScreen } from '@/features/auth/LoginScreen';
import { safeReturnUrl } from '@/lib/auth/returnUrl';

interface LoginSearch {
  returnUrl?: string;
}

export const Route = createFileRoute('/login')({
  validateSearch: (search: Record<string, unknown>): LoginSearch => ({
    returnUrl: safeReturnUrl(search.returnUrl),
  }),
  component: LoginScreen,
});
