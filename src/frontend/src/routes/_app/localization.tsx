import { createFileRoute } from '@tanstack/react-router';
import { LocalizationScreen } from '@/features/localization/LocalizationScreen';

export const Route = createFileRoute('/_app/localization')({
  component: LocalizationScreen,
});
