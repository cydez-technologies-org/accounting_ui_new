// Runs `ng serve` against a shared backend instead of a local API, so the site shows real data.
//   npm run start:dev-api                       -> DEV  (https://billingapi.cydeztechnologies.com)
//   npm run start:prod-api -- --branch 153      -> PROD (https://api.interface360.in), showing branch 153
// Browser requests go through a proxy to that server; server-side rendering calls it directly.
// --branch <id> (or ?branchId=<id> on any page) picks a branch by number, for servers that can't look up
// web addresses yet. Without it, the shop comes from ?host=<subdomain> / environment.development.ts.
// Read-only: the site only calls public GET endpoints.
import { spawn } from 'node:child_process';
import { writeFileSync } from 'node:fs';

const targets = {
  dev: 'https://billingapi.cydeztechnologies.com',
  prod: 'https://api.interface360.in',
};

const [which, ...rest] = process.argv.slice(2);
const target = targets[which];
if (!target) {
  console.error(`Usage: node scripts/serve-remote-api.mjs <${Object.keys(targets).join('|')}> [--branch <id>] [ng serve options]`);
  process.exit(1);
}

let branch = '';
const ngArgs = [];
for (let i = 0; i < rest.length; i++) {
  if (rest[i] === '--branch') branch = rest[++i] ?? '';
  else ngArgs.push(rest[i]);
}

const proxyFile = '.angular/proxy.remote.json';
const route = { target, secure: true, changeOrigin: true };
writeFileSync(proxyFile, JSON.stringify({ '/api': route, '/uploads': route }, null, 2));
console.log(`Storefront -> ${which.toUpperCase()} API ${target}${branch ? `, branch ${branch}` : ''}`);

const child = spawn('npx', ['ng', 'serve', '--proxy-config', proxyFile, ...ngArgs], {
  stdio: 'inherit',
  shell: true,
  env: { ...process.env, API_INTERNAL_URL: target, DEV_BRANCH_ID: branch },
});
child.on('exit', (code) => process.exit(code ?? 0));
