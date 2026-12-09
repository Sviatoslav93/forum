// Uploads the collection and the environment in this folder to your Postman workspace through the
// Postman API. The Postman app syncs with the workspace, so it shows the update without a manual import.
//
//   POSTMAN_API_KEY=<key> node postman/push.mjs [--dry-run]
//
// POSTMAN_API_KEY        required. Postman → avatar → Settings → API keys. Keep it out of the repo.
// POSTMAN_WORKSPACE_ID   optional. Where to create the collection and environment the first time,
//                        and where to look for them (otherwise every workspace you can see).
//
// Finds the collection and the environment by name. Updates them if they exist, creates them if not.
// Secret environment values that are empty in the file (bffClientSecret) keep the value already
// in Postman, so pushing never wipes the secret you entered there.

import { readFile } from 'node:fs/promises';

const api = 'https://api.getpostman.com';
const here = new URL('.', import.meta.url);
const dryRun = process.argv.includes('--dry-run');
const key = process.env.POSTMAN_API_KEY;
const workspace = process.env.POSTMAN_WORKSPACE_ID;

if (!key && !dryRun) {
  fail('Set POSTMAN_API_KEY (Postman → Settings → API keys), or pass --dry-run.');
}

const collection = JSON.parse(await readFile(new URL('forum.postman_collection.json', here), 'utf8'));
const environment = JSON.parse(await readFile(new URL('forum.local.postman_environment.json', here), 'utf8'));

await pushCollection(collection);
await pushEnvironment(environment);

async function pushCollection(file) {
  const name = file.info.name;
  // The URL picks the target; Postman keeps its own id for the collection.
  const body = { collection: { ...file, info: { ...file.info, _postman_id: undefined } } };
  if (dryRun) return console.log(`[dry run] collection "${name}": ${file.item.length} folders`);

  const { collections } = await call('GET', withWorkspace('/collections'));
  const existing = single(collections.filter(c => c.name === name), `collection "${name}"`);
  if (existing) {
    await call('PUT', `/collections/${existing.uid}`, body);
    console.log(`Updated collection "${name}" (${existing.uid})`);
  } else {
    const { collection: created } = await call('POST', withWorkspace('/collections'), body);
    console.log(`Created collection "${name}" (${created.uid})`);
  }
}

async function pushEnvironment(file) {
  const name = file.name;
  const values = file.values.map(({ key: k, value, type, enabled }) => ({ key: k, value, type, enabled }));
  if (dryRun) return console.log(`[dry run] environment "${name}": ${values.map(v => v.key).join(', ')}`);

  const { environments } = await call('GET', withWorkspace('/environments'));
  const existing = single(environments.filter(e => e.name === name), `environment "${name}"`);
  if (existing) {
    const { environment: current } = await call('GET', `/environments/${existing.uid}`);
    const kept = new Map(current.values.map(v => [v.key, v.value]));
    for (const v of values) {
      if (v.type === 'secret' && !v.value && kept.get(v.key)) v.value = kept.get(v.key);
    }
    await call('PUT', `/environments/${existing.uid}`, { environment: { name, values } });
    console.log(`Updated environment "${name}" (${existing.uid}); secrets already in Postman kept`);
  } else {
    const { environment: created } = await call('POST', withWorkspace('/environments'), {
      environment: { name, values },
    });
    console.log(`Created environment "${name}" (${created.uid}); set bffClientSecret in Postman`);
  }
}

function withWorkspace(path) {
  return workspace ? `${path}?workspace=${encodeURIComponent(workspace)}` : path;
}

function single(matches, what) {
  if (matches.length > 1) {
    fail(`More than one ${what} in Postman (${matches.map(m => m.uid).join(', ')}). Delete or rename the extras.`);
  }
  return matches[0];
}

async function call(method, path, body) {
  const response = await fetch(api + path, {
    method,
    headers: { 'X-Api-Key': key, 'Content-Type': 'application/json' },
    body: body && JSON.stringify(body),
  });
  const text = await response.text();
  if (!response.ok) fail(`${method} ${path} → ${response.status}: ${text.slice(0, 500)}`);
  return JSON.parse(text);
}

function fail(message) {
  console.error(message);
  process.exit(1);
}
