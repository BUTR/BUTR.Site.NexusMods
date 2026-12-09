import { useQueryClient } from '@tanstack/react-query';
import {
  useLinkManagerPaginated,
  useLinkManagerAddUserModLink,
  useLinkManagerRemoveUserModLink,
} from '@/api/generated/link-manager/link-manager';
import {
  useModToModuleAddModToModule,
  useModToModuleRemoveModFromModule,
} from '@/api/generated/mod-to-module/mod-to-module';
import {
  useNexusModsUserToModuleAddModuleManualLink,
  useNexusModsUserToModuleRemoveModuleManualLink,
} from '@/api/generated/nexus-mods-user-to-module/nexus-mods-user-to-module';
import { IntegrationType } from '@/api/generated/model/integrationType';
import { ModProviderType } from '@/api/generated/model/modProviderType';
import { AppUserToModLinkType } from '@/api/generated/model/appUserToModLinkType';
import type { PagingOfManualLinkModel } from '@/api/generated/model/pagingOfManualLinkModel';
import { unwrap } from '@/api/http';
import { formatUtc, pagerFromMetadata } from '@/api/adapters';
import type { ManualLink, LinkKind } from './types';

// Identity chip to IntegrationType; 'None' means the site account id.
function identityIntegrationType(identity: string): IntegrationType {
  switch (identity) {
    case 'nexusmods':
      return IntegrationType.NexusMods;
    case 'steam':
      return IntegrationType.Steam;
    case 'github':
      return IntegrationType.GitHub;
    case 'discord':
      return IntegrationType.Discord;
    case 'gog':
      return IntegrationType.GOG;
    default:
      return IntegrationType.None;
  }
}

function providerEnum(provider: string): ModProviderType {
  return ModProviderType[provider as keyof typeof ModProviderType] ?? ModProviderType.None;
}

/** Server ManualLinkKind to this feature's LinkKind, which keys TYPE_META. */
const LINK_KIND_BY_MODEL: Record<string, LinkKind | undefined> = {
  UserMod: 'userMod',
  UserModule: 'userModule',
  ModModule: 'modModule',
};

export function useManualLinks(page = 1, pageSize = 25) {
  const query = useLinkManagerPaginated(
    { filters: null, sorts: null, page, 'page-size': pageSize },
    { query: { placeholderData: (prev) => prev } },
  );

  const paging = query.data ? unwrap<PagingOfManualLinkModel | null>(query.data) : null;
  const links: ManualLink[] = (paging?.items ?? []).flatMap((l) => {
    // Unmapped server kinds are dropped rather than cast.
    const type = LINK_KIND_BY_MODEL[l.type];
    if (!type) return [];
    return [
      {
        type,
        from: l.from,
        to: l.to,
        provider: l.provider,
        fromName: l.fromName,
        toName: l.toName,
        byName: l.byName,
        kind: l.kind,
        by: l.by ?? '',
        date: l.date ? formatUtc(l.date) : '',
      },
    ];
  });

  return { query, links, pager: pagerFromMetadata(paging?.metadata) };
}

export function useLinkMutations() {
  const queryClient = useQueryClient();
  const invalidate = () =>
    queryClient.invalidateQueries({
      predicate: (q) => {
        const key = String(q.queryKey[0]);
        return (
          key.startsWith('/api/v1/link-manager') ||
          key.startsWith('/api/v1/mod-to-module') ||
          key.startsWith('/api/v1/user/mods')
        );
      },
    });

  const addModModule = useModToModuleAddModToModule();
  const removeModModule = useModToModuleRemoveModFromModule();
  const addUserMod = useLinkManagerAddUserModLink();
  const removeUserMod = useLinkManagerRemoveUserModLink();
  const addUserModule = useNexusModsUserToModuleAddModuleManualLink();
  const removeUserModule = useNexusModsUserToModuleRemoveModuleManualLink();

  const done = (onDone?: () => void) => ({ onSuccess: () => (invalidate(), onDone?.()) });

  return {
    createModModule: (
      provider: string,
      providerModId: string,
      moduleId: string,
      onDone?: () => void,
    ) =>
      addModModule.mutate(
        { data: { provider: providerEnum(provider), providerModId, moduleId } },
        done(onDone),
      ),
    removeModModule: (
      provider: string,
      providerModId: string,
      moduleId: string,
      onDone?: () => void,
    ) =>
      removeModModule.mutate(
        { data: { provider: providerEnum(provider), providerModId, moduleId } },
        done(onDone),
      ),

    createUserMod: (
      identity: string,
      userId: string,
      modProvider: string,
      providerModId: string,
      onDone?: () => void,
    ) =>
      addUserMod.mutate(
        {
          data: {
            userIntegrationType: identityIntegrationType(identity),
            userId,
            provider: providerEnum(modProvider),
            providerModId,
          },
        },
        done(onDone),
      ),
    // provider is the row's integration name, or null/empty for a site-account grant.
    removeUserMod: (
      userId: string,
      modId: string,
      linkType: string,
      provider: string | null | undefined,
      onDone?: () => void,
    ) =>
      removeUserMod.mutate(
        {
          data: {
            userId,
            modId,
            linkType:
              AppUserToModLinkType[linkType as keyof typeof AppUserToModLinkType] ??
              AppUserToModLinkType.ByStaff,
            userIntegrationType: provider
              ? (IntegrationType[provider as keyof typeof IntegrationType] ?? IntegrationType.None)
              : IntegrationType.None,
          },
        },
        done(onDone),
      ),

    createUserModule: (identity: string, userId: string, moduleId: string, onDone?: () => void) =>
      addUserModule.mutate(
        {
          params: {
            'user-integration-type': identityIntegrationType(identity),
            'user-id': userId,
            'module-id': moduleId,
          },
        },
        done(onDone),
      ),
    /** Feed rows carry the site user id, so removal resolves via identity 'site'. */
    removeUserModule: (userId: string, moduleId: string, onDone?: () => void) =>
      removeUserModule.mutate(
        {
          params: {
            'user-integration-type': IntegrationType.None,
            'user-id': userId,
            'module-id': moduleId,
          },
        },
        done(onDone),
      ),
  };
}
