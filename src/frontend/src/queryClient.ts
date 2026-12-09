import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query';
import { ApiError, apiErrorMessage } from '@/api/http';
import { showToast } from '@/components/app/toast';
import { queryRetryDelay, shouldRetryQuery } from '@/api/retry';

// A 401 signs the user out, which says enough.
const isSignOut = (error: unknown) => error instanceof ApiError && error.status === 401;

export const queryClient = new QueryClient({
  // A mutation that reports its own failure opts out with `meta: { errorToast: false }`.
  mutationCache: new MutationCache({
    onError: (error, _variables, _context, mutation) => {
      if (isSignOut(error) || mutation.options.onError || mutation.meta?.errorToast === false)
        return;
      showToast(apiErrorMessage(error), 'error');
    },
  }),
  // A failed first load renders in its screen (DataGrid `error`). A failed refetch keeps showing
  // the old data, so it is announced.
  queryCache: new QueryCache({
    onError: (error, query) => {
      if (isSignOut(error) || query.state.data === undefined) return;
      showToast(apiErrorMessage(error, 'Could not refresh the data.'), 'error');
    },
  }),
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      retry: shouldRetryQuery,
      retryDelay: queryRetryDelay,
      refetchOnWindowFocus: false,
    },
  },
});
