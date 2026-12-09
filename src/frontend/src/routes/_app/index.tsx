import { createFileRoute, redirect } from '@tanstack/react-router';

export const Route = createFileRoute('/_app/')({
  // <Navigate> re-fires on every render and loops against router transitions.
  beforeLoad: () => {
    throw redirect({ to: '/crash-reports' });
  },
});
