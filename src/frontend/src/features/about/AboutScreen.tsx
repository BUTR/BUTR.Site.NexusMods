import { ExternalLink } from 'lucide-react';
import { Card, CardBody } from '@/components/app/Card';
import { publicUrl } from '@/lib/publicUrl';

const LINKS = [
  { label: 'GitHub', href: 'https://github.com/BUTR/BUTR.Site.NexusMods' },
  { label: 'Discord', href: 'https://discord.gg/butr' },
  { label: 'Nexus Mods', href: 'https://www.nexusmods.com/mountandblade2bannerlord/users/2620006' },
];

export function AboutScreen() {
  return (
    <div className="mx-auto max-w-[720px] px-6 py-8">
      <div className="flex flex-col items-center text-center">
        <img src={publicUrl('favicon.svg')} alt="BUTR logo" className="h-16 w-16" />
        <h1 className="mt-3 text-[22px] font-semibold text-tx1">BUTR Site</h1>
        <div className="mt-1 text-[13px] text-tx3">
          by Bannerlord's Unofficial Tools &amp; Resources
        </div>
      </div>

      <Card className="mt-6">
        <CardBody className="flex flex-col gap-3 text-[14px] leading-relaxed text-tx2">
          <p>
            The BUTR Site collects and triages crash reports produced by the BLSE launcher and the
            ButterLib runtime library, turning raw Bannerlord crashes into searchable, deduplicated
            reports that mod authors can act on.
          </p>
          <p>
            It lets authors link the mods they own — across Nexus Mods, Steam Workshop, GitHub and
            GOG — so crashes can be attributed to the right module. On top of that it provides
            statistics dashboards and localization tooling for the modding community.
          </p>
          <p>
            BUTR is open source, built and maintained by volunteers. It is not affiliated with
            TaleWorlds Entertainment or Nexus Mods.
          </p>
        </CardBody>
      </Card>

      <div className="mt-6 flex flex-wrap items-center justify-center gap-3">
        {LINKS.map((link) => (
          <a
            key={link.label}
            href={link.href}
            target="_blank"
            rel="noreferrer"
            className="inline-flex h-8 items-center gap-1.5 rounded-input border border-bd3 bg-sf px-3 text-[13px] font-medium text-tx2 no-underline transition-colors hover:bg-hl hover:text-tx1 hover:no-underline"
          >
            {link.label}
            <ExternalLink size={14} className="text-tx4" />
          </a>
        ))}
      </div>
    </div>
  );
}
