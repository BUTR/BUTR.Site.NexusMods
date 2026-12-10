import { useEffect } from 'react';
import { createFileRoute } from '@tanstack/react-router';
import { useAuth } from '@/lib/auth/AuthContext';
import { Spinner } from '@/components/app/Spinner';

export const Route = createFileRoute('/logout')({
  component: LogoutScreen,
});

// eslint-disable-next-line react-refresh/only-export-components -- autoCodeSplitting moves route components into their own module
function LogoutScreen() {
  const { logout } = useAuth();
  useEffect(() => {
    logout();
  }, [logout]);
  return (
    <div className="flex h-full items-center justify-center">
      <Spinner label="Signing out…" />
    </div>
  );
}
