import { createFileRoute, redirect } from '@tanstack/react-router';

// URL from the previous Blazor client; redirect so old bookmarks keep working.
export const Route = createFileRoute('/statistics-top-exception-types')({
  beforeLoad: () => {
    throw redirect({ to: '/statistics/exception-types' });
  },
});
