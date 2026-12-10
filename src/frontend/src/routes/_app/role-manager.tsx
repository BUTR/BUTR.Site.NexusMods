import { createFileRoute } from '@tanstack/react-router';
import { RoleManagerScreen } from '@/features/roleManager/RoleManagerScreen';

export const Route = createFileRoute('/_app/role-manager')({
  component: RoleManagerScreen,
});
