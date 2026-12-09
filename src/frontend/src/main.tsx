import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { RouterProvider, createRouter } from '@tanstack/react-router';
import { QueryClientProvider } from '@tanstack/react-query';
import { LucideProvider } from 'lucide-react';
import { routeTree } from './routeTree.gen';
import { queryClient } from './queryClient';
import { ToastProvider } from './components/app/toast';
import { RoutePending } from './components/app/RoutePending';
import { initTheme } from './lib/theme';
import './styles/index.css';

const router = createRouter({
  routeTree,
  // Mirrors Vite's `base` (VITE_BASE) so routes resolve under a sub-path build.
  basepath: import.meta.env.BASE_URL,
  defaultPreload: 'intent',
  // Screens are code-split; delaying the skeleton by 150ms lets already-loaded routes switch
  // without a flash.
  defaultPendingComponent: RoutePending,
  defaultPendingMs: 150,
  defaultPendingMinMs: 300,
  context: { queryClient },
});

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router;
  }
}

async function bootstrap(): Promise<void> {
  initTheme();

  const rootEl = document.getElementById('root');
  if (!rootEl) throw new Error('#root not found');

  createRoot(rootEl).render(
    <StrictMode>
      <LucideProvider size={16} strokeWidth={1.5} className="shrink-0">
        <QueryClientProvider client={queryClient}>
          <ToastProvider>
            <RouterProvider router={router} />
          </ToastProvider>
        </QueryClientProvider>
      </LucideProvider>
    </StrictMode>,
  );
}

void bootstrap();
