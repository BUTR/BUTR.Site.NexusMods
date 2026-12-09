import { createFileRoute } from '@tanstack/react-router';
import { ExceptionTypesScreen } from '@/features/statistics/ExceptionTypesScreen';

export const Route = createFileRoute('/_app/statistics/exception-types')({
  component: ExceptionTypesScreen,
});
