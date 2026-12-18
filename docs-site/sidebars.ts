import type {SidebarsConfig} from '@docusaurus/plugin-content-docs';

const sidebars: SidebarsConfig = {
  wikiSidebar: [
    {
      type: 'category',
      label: 'Getting Started',
      collapsed: false,
      items: [
        'getting-started/overview',
        'getting-started/installation',
        {
          type: 'link',
          label: 'Build Transparency & Verification',
          href: '/build-verification',
        },
        'getting-started/quick-start',
        'getting-started/faq',
      ],
    },
    {
      type: 'category',
      label: 'Playable Races',
      collapsed: false,
      items: [
        'races/overview',
        'races/western-hive',
        'races/southern-hive',
        'races/deadhive-fogmen',
        'races/queens',
      ],
    },
    {
      type: 'category',
      label: 'Gameplay Mechanics',
      collapsed: false,
      items: [
        'mechanics/hive-birth',
        'mechanics/predatory-feeding',
        'mechanics/faction-relations',
        'mechanics/recruitment',
        'mechanics/hive-buildings-and-blueprints',
      ],
    },
    {
      type: 'category',
      label: 'Mod Settings',
      collapsed: true,
      items: [
        'settings/reference',
      ],
    },
    {
      type: 'category',
      label: 'Compatibility',
      collapsed: true,
      items: [
        'compatibility/overview',
        'compatibility/how-compatibility-works',
        {
          type: 'category',
          label: 'Hive Lineages',
          collapsed: true,
          items: [
            'compatibility/lineages/pearl-hive',
            'compatibility/lineages/primordial-hive',
            'compatibility/lineages/northern-hive',
            'compatibility/lineages/dark-hive',
            'compatibility/lineages/veil-hive',
            'compatibility/lineages/ashen-hive',
            'compatibility/lineages/visceral-hive',
            'compatibility/lineages/eastern-hive',
            'compatibility/lineages/midland-hive',
            'compatibility/lineages/ashland-hive',
            'compatibility/lineages/feral-hive',
            'compatibility/lineages/sandstorm-hive',
            'compatibility/lineages/swampland-hive',
          ],
        },
        {
          type: 'category',
          label: 'Major Overhauls',
          collapsed: true,
          items: [
            'compatibility/overhauls/universal-wasteland-expansion',
            'compatibility/overhauls/ultimate-hive-mod',
          ],
        },
        {
          type: 'category',
          label: 'Equipment, Visuals & Castes',
          collapsed: true,
          items: [
            'compatibility/equipment-visuals/hives-expanded',
            'compatibility/equipment-visuals/queen-retexture',
            'compatibility/equipment-visuals/just-a-hiver-mod',
            'compatibility/equipment-visuals/hive-prosthetics',
            'compatibility/equipment-visuals/animation-collection-pack',
          ],
        },
        {
          type: 'category',
          label: 'Buildings & Research',
          collapsed: true,
          items: [
            'compatibility/buildings/hive-building-mods',
          ],
        },
        {
          type: 'category',
          label: 'Race Unlockers & Overlaps',
          collapsed: true,
          items: [
            'compatibility/unlockers/race-unlockers',
          ],
        },
        'compatibility/save-safety',
      ],
    },
    {
      type: 'category',
      label: 'Playstyles & Scenarios',
      collapsed: true,
      items: [
        'scenarios/overview',
        'scenarios/deadhive-queen',
        'scenarios/exiled-queen-and-troupe',
      ],
    },
    {
      type: 'category',
      label: 'Help & Reference',
      collapsed: true,
      items: [
        'help/troubleshooting',
        'help/known-limitations',
        {
          type: 'ref',
          id: 'getting-started/faq',
          label: 'FAQ',
        },
        'help/credits-and-changelog',
      ],
    },
  ],
};

export default sidebars;
