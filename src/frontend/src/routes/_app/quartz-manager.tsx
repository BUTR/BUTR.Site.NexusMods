import { createFileRoute } from '@tanstack/react-router';
import { QuartzManagerScreen } from '@/features/quartz/QuartzManagerScreen';

export const Route = createFileRoute('/_app/quartz-manager')({
  component: QuartzManagerScreen,
});
