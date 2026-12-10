import { createFileRoute } from '@tanstack/react-router';
import { LinkManagerScreen } from '@/features/linkManager/LinkManagerScreen';

export const Route = createFileRoute('/_app/link-manager')({
  component: LinkManagerScreen,
});
