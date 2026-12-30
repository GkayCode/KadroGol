import { spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { setTimeout as delay } from 'node:timers/promises';
import { createServer } from 'vite';

const web = fileURLToPath(new URL('.', import.meta.url));
const api = join(web, '..', 'backend', 'KadroGol.Api');
const local = join(process.env.LOCALAPPDATA || '', 'KadroGol', 'dotnet', 'dotnet.exe');
const origin = 'http://localhost:5000';
const home = 'http://localhost:5173';
const check = process.argv.includes('--check');

async function ready(url, marker) {
  try {
    const response = await fetch(url, { signal: AbortSignal.timeout(1500) });
    return response.ok && (await response.text()).includes(marker);
  } catch (error) {
    if (error.name === 'TimeoutError' || error.cause?.code === 'ECONNREFUSED') return false;
    throw error;
  }
}
const apiReady = () => ready(origin + '/api/locations/provinces', 'Adana');
let server, backend;
let stopping = false;
async function stop() {
  if (stopping) return;
  stopping = true;
  backend?.kill();
  await server?.close();
  if (check) process.exit(process.exitCode ?? 0);
}
async function start() {
  process.chdir(web);
  if (!(await apiReady())) {
    console.log('KadroGol API derleniyor...');
    await new Promise((resolve, reject) => {
      const build = spawn('dotnet', ['build', '--nologo', '--verbosity', 'quiet'], {
        cwd: api,
        stdio: 'inherit',
        windowsHide: true,
      });
      build.once('error', reject);
      build.once('exit', (code) => (code === 0 ? resolve() : reject(new Error('API derlenemedi.'))));
    });
    backend = spawn(existsSync(local) ? local : 'dotnet', ['bin/Debug/net8.0/KadroGol.Api.dll'], {
      cwd: api,
      stdio: 'inherit',
      windowsHide: true,
      env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', ASPNETCORE_URLS: origin },
    });
    backend.once('error', (error) => {
      console.error(error);
      process.exitCode = 1;
      void stop();
    });
    backend.once('exit', (code) => {
      if (!stopping) {
        console.error('API durdu.', code);
        process.exitCode = 1;
        void stop();
      }
    });
    for (let i = 0; !(await apiReady()); i++) {
      if (stopping || i >= 90) throw new Error('API başlatılamadı. SQL Server ve 5000 portunu kontrol edin.');
      await delay(500);
    }
  }
  if (!(await ready(home, 'property="og:site_name" content="KadroGol"'))) {
    server = await createServer({ root: web, server: { host: 'localhost', port: 5173, strictPort: true } });
    await server.listen();
    if (!(await ready(home, 'property="og:site_name" content="KadroGol"'))) throw new Error('Arayüz yanıt vermedi.');
  }
  console.log('KadroGol hazır — ' + home + '  Kapatmak için Ctrl+C');
  if (check) return stop();
  if (server) server.openBrowser();
  else spawn('explorer.exe', [home], { windowsHide: true, stdio: 'ignore' }).unref();
}
process.once('SIGINT', stop);
process.once('SIGTERM', stop);
try {
  await start();
} catch (error) {
  console.error(error);
  process.exitCode = 1;
  await stop();
  if (!check) await delay(15000);
}
