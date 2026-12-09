export type LinkKind = 'userMod' | 'userModule' | 'modModule';

export interface ManualLink {
  type: LinkKind;
  /** Raw id used for removal (user id, mod GUID, or provider mod id). */
  from: string;
  to: string;
  /**
   * Routes removal: ModProviderType name (modModule) or IntegrationType name (userMod);
   * null means a site-account link.
   */
  provider?: string | null;
  /** Human-readable resolutions; null when the raw value is already readable or unresolved. */
  fromName?: string | null;
  toName?: string | null;
  byName?: string | null;
  /** Fully-qualified enum value, e.g. 'AppUserToModLinkType.ByStaff'. */
  kind: string;
  by: string;
  date: string;
}
