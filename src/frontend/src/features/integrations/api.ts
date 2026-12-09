import { useCallback, useEffect } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  userIntegrationsList,
  userIntegrationsDetach,
  userIntegrationsDetachPreview,
  userIntegrationsMerge,
  userIntegrationsRemovePreview,
} from '@/api/generated/user-integrations/user-integrations';
import {
  discordOAuthUrl,
  discordAddLink,
  discordRemoveLink,
} from '@/api/generated/discord/discord';
import { gitHubOAuthUrl, gitHubAddLink, gitHubRemoveLink } from '@/api/generated/git-hub/git-hub';
import { gOGOAuthUrl, gOGAddLink, gOGRemoveLink } from '@/api/generated/gog/gog';
import { steamOpenIdLinkUrl, steamAddLink, steamRemoveLink } from '@/api/generated/steam/steam';
import { IntegrationType } from '@/api/generated/model/integrationType';
import type { DiscordOAuthUrlModel } from '@/api/generated/model/discordOAuthUrlModel';
import type { GitHubOAuthUrlModel } from '@/api/generated/model/gitHubOAuthUrlModel';
import type { GOGOAuthUrlModel } from '@/api/generated/model/gOGOAuthUrlModel';
import type { SteamOpenIdUrlModel } from '@/api/generated/model/steamOpenIdUrlModel';
import type { LinkIntegrationResultModel } from '@/api/generated/model/linkIntegrationResultModel';
import type { AccountMergeConflictModel } from '@/api/generated/model/accountMergeConflictModel';
import type { UserIntegrationModel } from '@/api/generated/model/userIntegrationModel';
import type { IntegrationDetachPreviewModel } from '@/api/generated/model/integrationDetachPreviewModel';
import type { IntegrationRemovePreviewModel } from '@/api/generated/model/integrationRemovePreviewModel';
import { unwrap } from '@/api/http';

/**
 * Link flows run OAuth in a new tab: CSRF state lives in localStorage (not sessionStorage) so the
 * new tab can read it, and success is broadcast the same way so the originating tab refreshes.
 * The JWT bakes integration state at login and never refreshes it, so linked state is always read
 * from the API. A conflict carries a single-use merge ticket; confirming redeems it instead of
 * re-running OAuth. GOG's redirect never returns to this app, so GOG uses a manual paste flow.
 */

/** Providers that redirect back to the callback route; GOG uses the paste flow instead. */
export type RedirectProvider = 'GitHub' | 'Discord' | 'Steam';
export type LinkableProvider = RedirectProvider | 'GOG';

const stateKey = (provider: RedirectProvider) => `link_state_${provider.toLowerCase()}`;

// Cross-tab signal: the callback tab bumps this on success; other tabs invalidate on 'storage'.
const INTEGRATIONS_SIGNAL_KEY = 'butr_integrations_updated';
function signalIntegrationsChanged(): void {
  try {
    localStorage.setItem(INTEGRATIONS_SIGNAL_KEY, String(Date.now()));
  } catch {
    /* storage unavailable; the same-tab invalidate still runs */
  }
}

interface LinkOutcome {
  linked: boolean;
  conflict: AccountMergeConflictModel | null;
}

export async function startProviderLink(
  provider: RedirectProvider,
  { sameTab = false }: { sameTab?: boolean } = {},
): Promise<void> {
  // Opened synchronously within the click gesture so popup blockers allow it; the URL is set after
  // the async fetch.
  const tab = sameTab ? null : window.open('', '_blank');

  let url: string;
  try {
    switch (provider) {
      case 'Discord': {
        const model = unwrap<DiscordOAuthUrlModel | null>(await discordOAuthUrl());
        if (!model) throw new Error('Could not get the Discord authorization URL.');
        localStorage.setItem(stateKey(provider), model.state);
        url = model.url;
        break;
      }
      case 'GitHub': {
        const model = unwrap<GitHubOAuthUrlModel | null>(await gitHubOAuthUrl());
        if (!model) throw new Error('Could not get the GitHub authorization URL.');
        localStorage.setItem(stateKey(provider), model.state);
        url = model.url;
        break;
      }
      case 'Steam': {
        // The link URL carries a server nonce bound to this account; AddLink rejects assertions without it.
        const model = unwrap<SteamOpenIdUrlModel | null>(await steamOpenIdLinkUrl());
        if (!model) throw new Error('Could not get the Steam sign-in URL.');
        url = model.url;
        break;
      }
    }
  } catch (e) {
    tab?.close();
    throw e;
  }

  if (tab) tab.location.href = url;
  else window.location.assign(url); // popup blocked: fall back to same-tab navigation
}

export async function completeProviderLink(
  provider: RedirectProvider,
  search: Record<string, string>,
): Promise<LinkOutcome> {
  if (provider === 'Discord' || provider === 'GitHub') {
    const expected = localStorage.getItem(stateKey(provider));
    localStorage.removeItem(stateKey(provider));
    if (!expected || search.state !== expected) throw new Error('State verification failed.');
  }

  // Never merges here: a conflict returns a single-use ticket that confirmAccountMerge redeems.
  const res =
    provider === 'Steam'
      ? await steamAddLink({ queries: search, merge: false })
      : provider === 'Discord'
        ? await discordAddLink({ code: search.code ?? '', merge: false })
        : await gitHubAddLink({ code: search.code ?? '', merge: false });

  const value = unwrap<LinkIntegrationResultModel | null>(res);
  if (!value) throw new Error('Failed to link.');
  if (value.linked) signalIntegrationsChanged();
  return { linked: value.linked, conflict: value.conflict ?? null };
}

export async function getGogAuthUrl(): Promise<string> {
  const model = unwrap<GOGOAuthUrlModel | null>(await gOGOAuthUrl());
  if (!model) throw new Error('Could not get the GOG authorization URL.');
  return model.url;
}

// Never merges here: a conflict returns a single-use ticket that confirmAccountMerge redeems.
export async function completeGogLink(pastedUrl: string): Promise<LinkOutcome> {
  let code: string | null;
  try {
    code = new URL(pastedUrl.trim()).searchParams.get('code');
  } catch {
    throw new Error('That does not look like a valid URL.');
  }
  if (!code) throw new Error('The pasted URL has no "code" parameter.');

  const value = unwrap<LinkIntegrationResultModel | null>(await gOGAddLink({ code, merge: false }));
  if (!value) throw new Error('Failed to link.');
  if (value.linked) signalIntegrationsChanged();
  return { linked: value.linked, conflict: value.conflict ?? null };
}

// Redeems the conflict's single-use ticket instead of re-running the OAuth/OpenID round trip.
export async function confirmAccountMerge(ticket: string): Promise<void> {
  await userIntegrationsMerge({ ticket });
  signalIntegrationsChanged();
}

export async function removeProviderLink(provider: LinkableProvider): Promise<void> {
  switch (provider) {
    case 'Discord':
      await discordRemoveLink();
      break;
    case 'GitHub':
      await gitHubRemoveLink();
      break;
    case 'GOG':
      await gOGRemoveLink();
      break;
    case 'Steam':
      await steamRemoveLink();
      break;
  }
}

// Disconnect, unlike detach, deletes the roles on this identity instead of moving them.
export async function fetchRemovePreview(
  provider: LinkableProvider,
): Promise<IntegrationRemovePreviewModel> {
  return (
    unwrap<IntegrationRemovePreviewModel | null>(
      await userIntegrationsRemovePreview(IntegrationType[provider]),
    ) ?? {
      listings: [],
      roles: [],
    }
  );
}

/** Split the identity out into a fresh account; the caller keeps their session. */
export async function detachProvider(provider: LinkableProvider): Promise<void> {
  await userIntegrationsDetach(IntegrationType[provider]);
}

// Detaching is one-way, so the caller confirms against this list first.
export async function fetchDetachPreview(
  provider: LinkableProvider,
): Promise<IntegrationDetachPreviewModel[]> {
  return (
    unwrap<IntegrationDetachPreviewModel[] | null>(
      await userIntegrationsDetachPreview(IntegrationType[provider]),
    ) ?? []
  );
}

const INTEGRATIONS_KEY = ['/api/v1/user/integrations'] as const;

/** Fresh linked-identity state, keyed by IntegrationType name. */
export function useLinkedIntegrations(enabled: boolean) {
  const query = useQuery({
    queryKey: INTEGRATIONS_KEY,
    queryFn: () => userIntegrationsList(),
    enabled,
  });
  const invalidate = useInvalidateIntegrations();

  // A link finished in the OAuth tab broadcasts through localStorage; refetch on that signal.
  useEffect(() => {
    const onStorage = (e: StorageEvent) => {
      if (e.key === INTEGRATIONS_SIGNAL_KEY) invalidate();
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, [invalidate]);

  const items = query.data ? (unwrap<UserIntegrationModel[] | null>(query.data) ?? []) : [];
  const byType = new Map(items.map((x) => [x.type, x]));
  return { query, byType };
}

export function useInvalidateIntegrations() {
  const queryClient = useQueryClient();
  return useCallback(
    () => queryClient.invalidateQueries({ queryKey: INTEGRATIONS_KEY }),
    [queryClient],
  );
}
