import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { randomUUID } from 'node:crypto';
import { defineConfig, devices } from '@playwright/test';

const isolated = !process.env.E2E_API_ORIGIN && !process.env.E2E_BASE_URL;
if (isolated) {
  process.env.KG_ISOLATED_TEST_HOST = '1';
  const runtime = join(process.env.LOCALAPPDATA ?? '', 'KadroGol', 'dotnet');
  if (process.platform === 'win32' && existsSync(join(runtime, 'dotnet.exe'))) {
    process.env.DOTNET_ROOT_X64 ??= runtime;
  }
  for (const role of ['PLAYER', 'MANAGER', 'ADMIN']) {
    process.env['E2E_' + role + '_EMAIL'] ??= role.toLowerCase() + '@example.test';
    process.env['E2E_' + role + '_PASSWORD'] ??= randomUUID() + 'Az!';
  }
  process.env.E2E_REGISTER_EMAIL ??= 'new-player@example.test';
  process.env.E2E_REGISTER_MANAGER_EMAIL ??= 'new-manager@example.test';
  process.env.VITE_API_URL = 'http://127.0.0.1:5189/api';
  process.env.E2E_BASE_URL ??= 'http://localhost:5190';
}

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  reporter: 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
    trace: 'retain-on-failure',
    ...devices['Desktop Chrome'],
  },
  webServer: [
    ...(isolated
      ? [
          {
            command: 'dotnet run --project ../backend/KadroGol.E2E --no-launch-profile',
            url: 'http://127.0.0.1:5189/api/locations/provinces',
            timeout: 120000,
            reuseExistingServer: false,
          },
        ]
      : []),
    {
      command: 'npm run dev -- --host localhost --strictPort' + (isolated ? ' --port 5190' : ''),
      url: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
      reuseExistingServer: !isolated && !process.env.CI,
      timeout: 60_000,
    },
  ],
});
