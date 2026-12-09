import { createFileRoute, redirect } from '@tanstack/react-router';

// URL from the previous Blazor client; redirect so old bookmarks keep working.
export const Route = createFileRoute('/crash-reports-viewer')({
  beforeLoad: () => {
    throw redirect({ to: '/crash-reports' });
  },
});
