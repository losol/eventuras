import { readFileSync } from 'node:fs';
import path from 'node:path';

import { withSentryConfig } from '@sentry/nextjs/config';
import type { NextConfig } from 'next';
import createNextIntlPlugin from 'next-intl/plugin';

const pkg = JSON.parse(readFileSync(path.resolve(__dirname, 'package.json'), 'utf-8'));

const scriboDist = './node_modules/@eventuras/scribo-markdown/dist';

const nextConfig: NextConfig = {
  output: 'standalone',

  // next requires @swc/helpers via its `module-sync` export condition on
  // Node >= 22.10, but file tracing resolves the `require` condition and only
  // ships the cjs files — crashing the standalone server on startup
  // (vercel/next.js#90567). Force the whole (tiny) package into the trace.
  outputFileTracingIncludes: {
    '/**': ['../../node_modules/.pnpm/@swc+helpers@*/node_modules/@swc/helpers/**'],
  },

  env: {
    BUILD_GIT_SHA: process.env.GIT_SHA ?? 'unknown',
    BUILD_TIME: new Date().toISOString(),
    BUILD_VERSION: pkg.version ?? 'unknown',
  },

  turbopack: {
    // Explicitly set monorepo root to avoid Next.js picking up a stray lockfile
    // from a parent directory (e.g. ~/package-lock.json) which breaks workspace
    // package resolution.
    root: path.resolve(__dirname, '../..'),
    // 0.11.2 exports TypeScript sources that Next can't resolve; remove when it exports dist.
    resolveAlias: {
      '@eventuras/scribo-markdown': `${scriboDist}/main.js`,
      '@eventuras/scribo-markdown/plugins/callout': `${scriboDist}/callout.js`,
      '@eventuras/scribo-markdown/plugins/schedule': `${scriboDist}/schedule.js`,
    },
  },

  transpilePackages: [
    '@eventuras/smartform',
    '@eventuras/fides-auth-next',
    '@eventuras/markdown',
    '@xstate/store',
    '@xstate/store-react',
  ],

  allowedDevOrigins: process.env.APPLICATION_URL
    ? [new URL(process.env.APPLICATION_URL).hostname]
    : [],

  reactStrictMode: true,

  images: {
    unoptimized: true,
  },
};

const withNextIntl = createNextIntlPlugin();

export default withSentryConfig(withNextIntl(nextConfig), {
  silent: !process.env.CI,
  tunnelRoute: '/monitoring',
  // GlitchTip does not accept sourcemap uploads — omit org/project/authToken
  // so the Sentry CLI does not try to upload during build.
  // Strip Sentry's debug logging to keep the client bundle small (matches
  // apps/historia's webpack treeshake config; addresses prior bundle-size
  // concern that motivated removing Sentry from the frontend in #743).
  webpack: {
    treeshake: { removeDebugLogging: true },
  },
});
