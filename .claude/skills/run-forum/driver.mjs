#!/usr/bin/env node
// Drives the Forum system: starts the Aspire AppHost in the background, signs in as a seeded demo user
// over HTTP (authorization code + PKCE, as the BFF does) and calls the Discussions and Moderation APIs
// with the token.
//
//   node .claude/skills/run-forum/driver.mjs <command> [args]
//
//   up                       start the AppHost (background) and wait until every service is healthy
//   status                   health of each service
//   token [email]            sign in, print the access token's claims (token cached for later calls)
//   list [limit] [before]    GET /api/posts
//   create <text> [email]    POST /api/posts as the user (default alice@forum.test)
//   report <postId> [email] [category] [text]   POST /api/reports: report the post's author
//   reported <email|userId>  GET /api/reports/users/{id}: the reports about a user and the threshold
//   call <METHOD> <path> [json] [email]   any API request with the user's token (/api/reports/** goes
//                            to Moderation, everything else to Discussions)
//   logs [lines]             tail of the AppHost log
//   down                     stop the AppHost and everything it started
//
// State (pid, log, generated client secret, cached tokens) lives in <os tmp>/forum-run/.

import { spawn, execSync } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, openSync, readFileSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../../..');
const stateDir = join(tmpdir(), 'forum-run');
const statePath = join(stateDir, 'state.json');
const logPath = join(stateDir, 'apphost.log');

const urls = {
  identity: 'http://localhost:5300',
  discussions: 'http://localhost:5400',
  moderation: 'http://localhost:5500',
  bff: 'http://localhost:5200',
  client: 'http://localhost:4200',
};
const clientId = 'forum-bff';
const redirectUri = 'http://localhost:5200/signin-oidc';
const demoPassword = 'forum-demo';
const defaultUser = 'alice@forum.test';

const [command = 'help', ...args] = process.argv.slice(2);
const commands = { up, down, status, token, list, create, report, reported, call, logs, help };
if (!commands[command]) fail(`Unknown command "${command}". Run: node driver.mjs help`);
await commands[command](...args);

// ---- lifecycle -------------------------------------------------------------------------------

async function up() {
  const state = readState();
  if (state.pid && alive(state.pid)) {
    console.log(`AppHost already running (pid ${state.pid}).`);
    return waitHealthy();
  }

  const busy = (await health()).filter(([, ok]) => ok).map(([n]) => n);
  if (busy.length) {
    fail(`Already answering: ${busy.join(', ')}. Another AppHost is running (its client secret is unknown to the driver); stop it first.`);
  }

  mkdirSync(stateDir, { recursive: true });
  // The AppHost normally generates this secret; supplying it makes it known to the driver.
  // Identity re-registers the forum-bff client with it on every start.
  const secret = randomBytes(24).toString('hex');
  const out = openSync(logPath, 'w');
  const child = spawn('dotnet', ['run', '--project', 'src/Forum.AppHost'], {
    cwd: root,
    detached: true,
    windowsHide: true,
    stdio: ['ignore', out, out],
    env: { ...process.env, 'Parameters__bff-client-secret': secret },
  });
  child.unref();
  writeState({ pid: child.pid, secret, tokens: {} });
  console.log(`AppHost starting (pid ${child.pid}), log: ${logPath}`);
  await waitHealthy();
}

async function down() {
  const { pid } = readState();
  if (!pid || !alive(pid)) {
    console.log('AppHost is not running.');
  } else {
    killTree(pid);
    for (let i = 0; i < 60 && alive(pid); i++) await sleep(500);
    console.log(alive(pid) ? `pid ${pid} still alive` : `Stopped AppHost (pid ${pid}).`);
  }
  removeLeftoverContainers();
  rmSync(statePath, { force: true });
}

// A killed AppHost does not always get to remove its session containers (postgres). Remove ours:
// Aspire labels them persistent=false and mounts the forum.apphost-*-postgres-data volume, which stays.
function removeLeftoverContainers() {
  let ids = [];
  try {
    ids = execSync('docker ps -aq --filter label=com.microsoft.developer.usvc-dev.persistent=false', { encoding: 'utf8' })
      .split(/\s+/)
      .filter(Boolean);
  } catch {
    return; // Docker not running: nothing to clean up
  }
  for (const id of ids) {
    const mounts = execSync(`docker inspect ${id} --format "{{index .Config.Labels \\"com.microsoft.developer.usvc-dev.mountsLabel\\"}}"`, {
      encoding: 'utf8',
    });
    if (mounts.includes('src=forum.apphost-')) {
      execSync(`docker rm -f ${id}`, { stdio: 'ignore' });
      console.log(`Removed leftover container ${id}`);
    }
  }
}

async function status() {
  for (const [name, ok] of await health()) console.log(`${ok ? 'up  ' : 'DOWN'} ${name}`);
}

async function waitHealthy(timeoutSeconds = 300) {
  const started = Date.now();
  let last = '';
  while ((Date.now() - started) / 1000 < timeoutSeconds) {
    const { pid } = readState();
    if (pid && !alive(pid)) fail(`AppHost exited. Last log lines:\n${tail(40)}`);
    const results = await health();
    const down = results.filter(([, ok]) => !ok).map(([n]) => n);
    if (down.length === 0) {
      console.log(`All services healthy after ${Math.round((Date.now() - started) / 1000)}s:`);
      for (const [name] of results) console.log(`  ${name.padEnd(12)} ${urls[name]}`);
      return;
    }
    const now = `waiting for: ${down.join(', ')}`;
    if (now !== last) console.log(now);
    last = now;
    await sleep(2000);
  }
  fail(`Timed out after ${timeoutSeconds}s. Last log lines:\n${tail(40)}`);
}

async function health() {
  const check = async (name, url) => {
    try {
      const r = await fetch(url, { signal: AbortSignal.timeout(3000) });
      return [name, r.ok];
    } catch {
      return [name, false];
    }
  };
  return Promise.all([
    check('identity', `${urls.identity}/health`),
    check('discussions', `${urls.discussions}/health`),
    check('moderation', `${urls.moderation}/health`),
    check('bff', `${urls.bff}/health`),
    check('client', urls.client),
  ]);
}

function logs(lines = '60') {
  console.log(tail(Number(lines)));
}

// ---- sign-in ---------------------------------------------------------------------------------

async function token(email = defaultUser) {
  const t = await accessToken(email, { fresh: true });
  const claims = JSON.parse(Buffer.from(t.split('.')[1], 'base64url').toString());
  console.log(JSON.stringify({ sub: claims.sub, name: claims.name, aud: claims.aud, exp: new Date(claims.exp * 1000) }, null, 2));
  console.log(`\nAccess token (also cached in ${statePath}):\n${t}`);
}

async function accessToken(email, { fresh = false } = {}) {
  const state = readState();
  const cached = state.tokens?.[email];
  if (!fresh && cached && cached.expiresAt > Date.now() + 60_000) return cached.token;
  if (!state.secret) fail('No client secret: start the system with "up" first (the driver must start it to know the secret).');

  const jar = new Map();
  const send = async (url, init = {}) => {
    const cookie = [...jar].map(([k, v]) => `${k}=${v}`).join('; ');
    const r = await fetch(url, { ...init, redirect: 'manual', headers: { ...init.headers, ...(cookie && { cookie }) } });
    for (const c of r.headers.getSetCookie()) {
      const [pair] = c.split(';');
      const i = pair.indexOf('=');
      jar.set(pair.slice(0, i), pair.slice(i + 1));
    }
    return r;
  };
  const form = fields => ({
    method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams(fields).toString(),
  });

  const verifier = randomBytes(32).toString('base64url');
  const challenge = createHash('sha256').update(verifier).digest('base64url');
  const oauthState = randomBytes(12).toString('base64url');
  const authorizePath =
    '/connect/authorize?' +
    new URLSearchParams({
      client_id: clientId,
      response_type: 'code',
      redirect_uri: redirectUri,
      scope: 'openid email profile',
      code_challenge: challenge,
      code_challenge_method: 'S256',
      state: oauthState,
    });
  const loginUrl = `${urls.identity}/Account/Login?ReturnUrl=${encodeURIComponent(authorizePath)}`;

  const page = await send(loginUrl);
  const html = await page.text();
  const antiforgery = (html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/) ||
    html.match(/value="([^"]+)"[^>]*name="__RequestVerificationToken"/))?.[1];
  if (!antiforgery) fail(`Login page had no antiforgery token (status ${page.status}).`);

  const login = await send(
    loginUrl,
    form({ 'Input.Email': email, 'Input.Password': demoPassword, ReturnUrl: authorizePath, __RequestVerificationToken: antiforgery }),
  );
  if (login.status !== 302) fail(`Login as ${email} failed (status ${login.status}): unknown user, wrong password or blocked.`);

  const authorize = await send(urls.identity + authorizePath);
  const location = authorize.headers.get('location') ?? '';
  const code = new URL(location, urls.identity).searchParams.get('code');
  if (!code) fail(`Authorize returned no code (status ${authorize.status}, location ${location}).`);

  const tokenResponse = await send(
    `${urls.identity}/connect/token`,
    form({ grant_type: 'authorization_code', code, redirect_uri: redirectUri, code_verifier: verifier, client_id: clientId, client_secret: state.secret }),
  );
  const body = await tokenResponse.json();
  if (!tokenResponse.ok) fail(`Token request failed: ${JSON.stringify(body)}`);

  state.tokens = { ...state.tokens, [email]: { token: body.access_token, expiresAt: Date.now() + body.expires_in * 1000 } };
  // Remember who the email is, so "reported" still finds a user after they are blocked and can't sign in.
  const sub = JSON.parse(Buffer.from(body.access_token.split('.')[1], 'base64url').toString()).sub;
  state.users = { ...state.users, [email]: sub };
  writeState(state);
  return body.access_token;
}

// ---- APIs ------------------------------------------------------------------------------------

async function list(limit, before) {
  const query = new URLSearchParams({ ...(limit && { limit }), ...(before && { before }) });
  await call('GET', `/api/posts${query.size ? `?${query}` : ''}`);
}

async function create(text, email = defaultUser) {
  if (!text) fail('Usage: create <text> [email]');
  await call('POST', '/api/posts', JSON.stringify({ content: text }), email);
}

async function report(postId, email = defaultUser, category = 'Spam', text = 'Reported by the driver.') {
  if (!postId) fail('Usage: report <postId> [email] [category] [text]');
  await call('POST', '/api/reports', JSON.stringify({ postId, category, text }), email);
}

async function reported(user) {
  if (!user) fail('Usage: reported <email|userId>');
  let id = user;
  if (user.includes('@')) {
    id = readState().users?.[user];
    if (!id) {
      await accessToken(user);
      id = readState().users[user];
    }
  }
  await call('GET', `/api/reports/users/${id}`);
}

async function call(method = 'GET', path = '/api/posts', json, email = defaultUser) {
  const t = await accessToken(email);
  const base = path.startsWith('/api/reports') ? urls.moderation : urls.discussions;
  const r = await fetch(base + path, {
    method: method.toUpperCase(),
    headers: { authorization: `Bearer ${t}`, ...(json && { 'content-type': 'application/json' }) },
    body: json,
  });
  const text = await r.text();
  console.log(`${r.status} ${r.statusText}`);
  try {
    console.log(JSON.stringify(JSON.parse(text), null, 2));
  } catch {
    if (text) console.log(text);
  }
}

// ---- helpers ---------------------------------------------------------------------------------

function readState() {
  return existsSync(statePath) ? JSON.parse(readFileSync(statePath, 'utf8')) : {};
}

function writeState(state) {
  mkdirSync(stateDir, { recursive: true });
  writeFileSync(statePath, JSON.stringify(state, null, 2));
}

function alive(pid) {
  try {
    process.kill(pid, 0);
    return true;
  } catch {
    return false;
  }
}

function killTree(pid) {
  if (process.platform === 'win32') {
    execSync(`taskkill /PID ${pid} /T /F`, { stdio: 'ignore' });
  } else {
    process.kill(-pid, 'SIGTERM'); // detached: the AppHost leads its own process group
  }
}

function tail(lines) {
  return existsSync(logPath) ? readFileSync(logPath, 'utf8').split('\n').slice(-lines).join('\n') : '(no log yet)';
}

function sleep(ms) {
  return new Promise(r => setTimeout(r, ms));
}

function help() {
  console.log(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\n').slice(1, 21).map(l => l.replace(/^\/\/ ?/, '')).join('\n'));
}

function fail(message) {
  console.error(message);
  process.exit(1);
}
