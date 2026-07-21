import { readFile, writeFile } from 'node:fs/promises';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const templatePath = resolve(projectRoot, 'src/environments/environment.prod.template.ts');
const outputPath = resolve(projectRoot, 'src/environments/environment.prod.ts');
const placeholder = "'__API_ORIGIN__'";

function resolveApiOrigin(value) {
  if (!value) {
    return '';
  }

  let url;
  try {
    url = new URL(value);
  } catch {
    throw new Error('VITE_API_URL must be an absolute origin or empty.');
  }

  const normalizedInput = value.replace(/\/$/, '');
  if (url.origin !== normalizedInput || url.pathname !== '/' || url.search || url.hash) {
    throw new Error('VITE_API_URL must be an origin only, without a path, query, fragment, or trailing slash.');
  }

  return url.origin;
}

const apiOrigin = resolveApiOrigin(process.env.VITE_API_URL);
const template = await readFile(templatePath, 'utf8');
const occurrences = template.split(placeholder).length - 1;

if (occurrences !== 1) {
  throw new Error('Production environment template must contain exactly one API-origin placeholder.');
}

const generated = template.replace(placeholder, JSON.stringify(apiOrigin));
await writeFile(outputPath, generated, 'utf8');
