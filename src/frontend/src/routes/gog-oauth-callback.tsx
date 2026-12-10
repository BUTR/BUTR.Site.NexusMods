import { createFileRoute, redirect } from '@tanstack/react-router';

// GOG's OAuth redirect URI points at its own embed page; GOG linking uses the Profile paste flow.
export const Route = createFileRoute('/gog-oauth-callback')({
  beforeLoad: () => {
    throw redirect({ to: '/profile' });
  },
});
