import type { ModuleLinkProvenance } from '@/api/generated/model/moduleLinkProvenance';

// One mod holds any number of provider listings (sources); module ids, sharing and reports attach
// to the mod, not the listing.
export interface ModSource {
  provider: string; // NexusModsMod | SteamWorkshopItem | GitHubRepository
  id: string; // provider-specific id / owner/repo / url tail
  name: string; // the listing's display name
  linkType: string; // ByAPIConfirmation | ByStaff | BySystem
}

export interface ModModule {
  id: string;
  prov: ModuleLinkProvenance;
  /** Providers whose listings link this module; one module is often exposed by several. */
  providers: string[];
}

export interface Mod {
  key: string; // display key, e.g. M-1001
  modId: string; // surrogate backend id (GUID); mutations key off this
  name: string;
  modules: ModModule[];
  sharedWith: string[];
  reports: number; // last 30 days
  sources: ModSource[];
}
