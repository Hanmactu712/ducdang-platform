import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vitepress';
import { withMermaid } from 'vitepress-plugin-mermaid';

export default withMermaid(
  defineConfig({
    title: 'ducdang-platform',
    description: 'Unified DucDang.Platform (.NET 10) and ducdang_platform (Flutter) documentation portal.',
    base: '/ducdang-platform/',
    srcDir: '../docs',
    ignoreDeadLinks: false,
    cleanUrls: true,
    themeConfig: {
      search: {
        provider: 'local',
      },
      nav: [
        { text: 'Overview', link: '/overview/architecture' },
        { text: 'Quick Start', link: '/quickstart/backend' },
        { text: 'Backend (.NET 10)', link: '/backend/modular-composition' },
        { text: 'Frontend (Flutter)', link: '/frontend/flutter-core-architecture' },
        { text: 'Samples', link: '/samples/' },
        { text: 'Releases', link: '/releases/changelog' },
      ],
      sidebar: [
        {
          text: 'Overview',
          items: [
            { text: 'Home', link: '/' },
            { text: 'Architecture', link: '/overview/architecture' },
            { text: 'Compatibility Matrix', link: '/overview/compatibility' },
          ],
        },
        {
          text: 'Quick Start',
          items: [
            { text: 'Backend (DucDang.Platform)', link: '/quickstart/backend' },
            { text: 'Frontend (ducdang_platform)', link: '/quickstart/frontend' },
          ],
        },
        {
          text: 'Backend (12 Capabilities)',
          items: [
            { text: 'Modular Composition', link: '/backend/modular-composition' },
            { text: 'Configuration Matrix', link: '/backend/configuration-matrix' },
            { text: 'Brokers & Storage', link: '/backend/brokers-and-storage' },
            { text: 'Observability', link: '/backend/observability' },
            { text: 'Secrets & Security', link: '/backend/secrets-and-security' },
            { text: 'Payments & IAP', link: '/backend/payments-and-iap' },
            { text: 'Vietnam E-Invoicing', link: '/backend/vietnam-einvoicing' },
            { text: 'Migrations & CI/CD', link: '/backend/migrations-and-cicd' },
          ],
        },
        {
          text: 'Frontend (8 Capabilities)',
          items: [
            { text: 'Core Architecture & Design System', link: '/frontend/flutter-core-architecture' },
            { text: 'Auth & Security', link: '/frontend/flutter-auth-and-security' },
            { text: 'Payments & MoIT Compliance', link: '/frontend/flutter-payments-and-moit' },
            { text: 'Notifications & Observability', link: '/frontend/flutter-notifications-and-observability' },
          ],
        },
        {
          text: 'ADRs & Operations',
          items: [
            { text: 'ADR: Kernel Consolidation', link: '/architecture/adrs/ADR-047-01-kernel-infrastructure-consolidation' },
            { text: 'ADR: Core Backend Platform', link: '/architecture/adrs/ADR-059-01-core-backend-platform' },
            { text: 'ADR: Core Flutter Platform', link: '/architecture/adrs/ADR-061-01-core-flutter-platform' },
            { text: 'Flutter Security & Release', link: '/operations/flutter-security-and-release-hardening' },
            { text: 'Flutter Startup & Perf Gates', link: '/operations/flutter-startup-and-perf-gates' },
            { text: 'Runbook: DB Migration Failure', link: '/operations/platform-database-migration-failure' },
            { text: 'Runbook: RabbitMQ DLQ', link: '/operations/platform-rabbitmq-dlq-exhaustion' },
            { text: 'Runbook: Secret Vault Degraded', link: '/operations/secret-vault-refresh-degraded' },
            { text: 'Runbook: VN E-Invoice Outage', link: '/operations/vietnam-einvoice-outage-and-review' },
          ],
        },
        {
          text: 'Samples, Releases & Migration',
          items: [
            { text: 'Runnable Samples', link: '/samples/' },
            { text: 'Changelog & Releases', link: '/releases/changelog' },
            { text: 'Migrating From Legacy Platform', link: '/migration/from-legacy-platform' },
          ],
        },
      ],
      socialLinks: [
        { icon: 'github', link: 'https://github.com/Hanmactu712/ducdang-platform' },
      ],
      footer: {
        message: 'Released under the MIT License.',
        copyright: 'Copyright © 2026 Hanmactu712',
      },
    },
    mermaid: {},
    vite: {
      ssr: {
        noExternal: ['mermaid', 'vitepress-plugin-mermaid'],
      },
      resolve: {
        alias: [
          {
            find: /^vue\/server-renderer$/,
            replacement: path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../node_modules/vue/server-renderer/index.mjs'),
          },
          {
            find: /^vue$/,
            replacement: path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../node_modules/vue/index.mjs'),
          },
        ],
      },
    },
  }),
);
