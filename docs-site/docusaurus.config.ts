import fs from 'node:fs';
import path from 'node:path';
import {themes as prismThemes} from 'prism-react-renderer';
import type {Config} from '@docusaurus/types';
import type * as Preset from '@docusaurus/preset-classic';

const versionsPath = path.join(__dirname, 'versions.json');
const releasedVersions: string[] = fs.existsSync(versionsPath)
  ? (JSON.parse(fs.readFileSync(versionsPath, 'utf8')) as string[])
  : [];
const hasReleasedVersions = releasedVersions.length > 0;

const config: Config = {
  title: 'Playable Hivers Wiki',
  tagline: 'Player guide, mechanics reference, settings, and compatibility matrix for Playable Hivers on Meitou Client.',
  favicon: 'img/logo.svg',

  url: 'https://gardengoblin-kenshi-mods.github.io',
  baseUrl: '/Playable-Hivers/',

  organizationName: 'GardenGoblin-Kenshi-Mods',
  projectName: 'Playable-Hivers',
  trailingSlash: false,

  onBrokenLinks: 'throw',
  onBrokenAnchors: 'throw',

  markdown: {
    hooks: {
      onBrokenMarkdownLinks: 'throw',
    },
  },

  i18n: {
    defaultLocale: 'en',
    locales: ['en'],
  },

  presets: [
    [
      'classic',
      {
        docs: {
          routeBasePath: '/',
          sidebarPath: './sidebars.ts',
          editUrl: 'https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/edit/main/docs-site/',
          lastVersion: hasReleasedVersions ? releasedVersions[0] : 'current',
          versions: hasReleasedVersions
            ? {
                current: {
                  label: 'Dev',
                  path: 'dev',
                  banner: 'unreleased',
                },
              }
            : {
                current: {
                  label: 'Dev',
                  banner: 'unreleased',
                },
              },
        },
        blog: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      } satisfies Preset.Options,
    ],
  ],

  themeConfig: {
    colorMode: {
      defaultMode: 'dark',
      respectPrefersColorScheme: true,
    },
    navbar: {
      title: 'Playable Hivers',
      logo: {
        alt: 'Playable Hivers emblem',
        src: 'img/logo.svg',
      },
      items: [
        {
          type: 'docSidebar',
          sidebarId: 'wikiSidebar',
          position: 'left',
          label: 'Wiki',
        },
        {
          type: 'doc',
          docId: 'settings/reference',
          label: 'Settings',
          position: 'left',
        },
        {
          type: 'doc',
          docId: 'compatibility/overview',
          label: 'Compatibility',
          position: 'left',
        },
        {
          type: 'docsVersionDropdown',
          position: 'right',
          dropdownActiveClassDisabled: true,
        },
        {
          href: 'https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers',
          label: 'GitHub',
          position: 'right',
        },
      ],
    },
    footer: {
      style: 'dark',
      links: [
        {
          title: 'Wiki',
          items: [
            {label: 'Overview', to: '/'},
            {label: 'Installation & Requirements', to: '/getting-started/installation'},
            {label: 'Build Verification', to: '/build-verification'},
            {label: 'Predatory Feeding', to: '/mechanics/predatory-feeding'},
            {label: 'Settings Reference', to: '/settings/reference'},
          ],
        },
        {
          title: 'Compatibility',
          items: [
            {label: 'Supported Mods Matrix', to: '/compatibility/overview'},
            {label: 'How Compatibility Works', to: '/compatibility/how-compatibility-works'},
            {label: 'Save Safety & Mod Removal', to: '/compatibility/save-safety'},
          ],
        },
        {
          title: 'Project',
          items: [
            {
              label: 'GitHub Repository',
              href: 'https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers',
            },
            {
              label: 'Releases',
              href: 'https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases',
            },
            {
              label: 'Issue Tracker',
              href: 'https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues',
            },
            {
              label: 'Meitou Client',
              href: 'https://github.com/VlcekM/MeitouClient',
            },
          ],
        },
      ],
      copyright: `Playable Hivers by Garden Goblin · Licensed under GPLv3.`,
    },
    prism: {
      theme: prismThemes.github,
      darkTheme: prismThemes.dracula,
    },
    tableOfContents: {
      minHeadingLevel: 2,
      maxHeadingLevel: 4,
    },
  } satisfies Preset.ThemeConfig,
};

export default config;
