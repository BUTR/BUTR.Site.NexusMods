import { createFileRoute, redirect } from '@tanstack/react-router';

// URL from the previous Blazor client; redirect so old bookmarks keep working.
export const Route = createFileRoute('/assembly-string-editor')({
  beforeLoad: () => {
    throw redirect({ to: '/localization' });
  },
});
