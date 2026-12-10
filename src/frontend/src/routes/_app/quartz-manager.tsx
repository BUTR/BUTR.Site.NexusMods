import { createFileRoute } from '@tanstack/react-router';
import { QuartzManagerScreen } from '@/features/quartz/QuartzManagerScreen';
import { validateQuartzSearch } from '@/features/quartz/urlState';

export const Route = createFileRoute('/_app/quartz-manager')({
  // Filters and page live in the URL, so an execution page can link back to the same view.
  validateSearch: validateQuartzSearch,
  component: QuartzManagerScreen,
});
