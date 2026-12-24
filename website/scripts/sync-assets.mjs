import { copyFile, mkdir } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = dirname(fileURLToPath(import.meta.url));
const websiteRoot = resolve(__dirname, '..');
const repoRoot = resolve(websiteRoot, '..');

const copies = [
  {
    from: resolve(repoRoot, 'schemas/ytup.schema.json'),
    to: resolve(websiteRoot, 'public/schemas/ytup.schema.json'),
  },
  {
    from: resolve(repoRoot, 'schemas/ytup-playlist.schema.json'),
    to: resolve(websiteRoot, 'public/schemas/ytup-playlist.schema.json'),
  },
  {
    from: resolve(repoRoot, 'assets/icon.svg'),
    to: resolve(websiteRoot, 'public/favicon.svg'),
  },
  {
    from: resolve(repoRoot, 'assets/icon.svg'),
    to: resolve(websiteRoot, 'src/assets/icon.svg'),
  },
];

for (const { from, to } of copies) {
  await mkdir(dirname(to), { recursive: true });
  await copyFile(from, to);
}

console.log(`Synced ${copies.length} repository assets into website/.`);
