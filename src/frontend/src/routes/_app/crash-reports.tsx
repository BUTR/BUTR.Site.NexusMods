import { createFileRoute } from '@tanstack/react-router';
import { CrashReportsScreen } from '@/features/crashReports/CrashReportsScreen';
import { validateCrashSearch } from '@/features/crashReports/urlState';

export const Route = createFileRoute('/_app/crash-reports')({
  // The screen's whole state lives in the URL, so reload, history and shared links round-trip, and
  // other screens (Mods, Statistics) can deep-link into a filtered view.
  validateSearch: validateCrashSearch,
  component: CrashReportsScreen,
});
