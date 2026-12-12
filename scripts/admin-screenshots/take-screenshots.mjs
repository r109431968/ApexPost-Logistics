// Week 6, Part B: walks through the ApexPost Admin panel like a user and saves the screenshots in docs/week6/b-*.png.
// Start the API and the Admin panel first (scripts/week6-run.ps1), then run scripts/admin-screenshots.ps1, which sets:
//   APEXPOST_DEMO_PASSWORD  the fictional users' password (from user-secrets)
//   ADMIN_URL               default https://localhost:7341
//   TOKEN_MINUTES           the API token lifetime; 3 or less adds the "session expired" screenshots
// Every step is independent: a failed step is reported (and photographed in failed/), the next step still runs.
import { chromium } from 'playwright';
import { mkdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const base = (process.env.ADMIN_URL ?? 'https://localhost:7341').replace(/\/$/, '');
const password = process.env.APEXPOST_DEMO_PASSWORD;
const tokenMinutes = Number(process.env.TOKEN_MINUTES ?? '15');
const outDir = process.env.SHOT_DIR ?? path.resolve(here, '..', '..', 'docs', 'week6');
const failedDir = path.join(here, 'failed');

if (!password) {
  console.error('APEXPOST_DEMO_PASSWORD is not set (run scripts/admin-screenshots.ps1, it reads it from user-secrets).');
  process.exit(2);
}
mkdirSync(outDir, { recursive: true });
mkdirSync(failedDir, { recursive: true });

// Microsoft Edge is already installed on Windows, so nothing has to be downloaded. Fallback: Playwright's own Chromium.
async function launch() {
  try {
    return await chromium.launch({ channel: 'msedge', headless: true });
  } catch (edgeError) {
    try {
      return await chromium.launch({ headless: true });
    } catch {
      console.error('Neither Microsoft Edge nor Playwright Chromium could be started.');
      console.error('Run once:  npx playwright install chromium   (in scripts\\admin-screenshots)');
      console.error(edgeError.message.split('\n')[0]);
      process.exit(3);
    }
  }
}

const browser = await launch();
const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1366, height: 860 }, locale: 'en-GB' });
const page = await context.newPage();
page.setDefaultTimeout(20000);

const results = [];
const suffix = String(Date.now()).slice(-7);
const created = `APX-3${suffix}`;          // APX- + 8 digits, new on every run

async function shot(name, fullPage = false) {
  await page.waitForTimeout(500);           // Blazor renders over SignalR: give the last update a moment
  await page.screenshot({ path: path.join(outDir, `${name}.png`), fullPage });
  console.log(`  saved docs/week6/${name}.png`);
}

async function step(name, action) {
  try {
    await action();
    results.push(`OK      ${name}   (${page.url()})`);
  } catch (error) {
    const first = String(error.message ?? error).split('\n')[0];
    results.push(`FAILED  ${name}   (${page.url()})   ${first}`);
    console.log(`  FAILED ${name}: ${first}`);
    try { await page.screenshot({ path: path.join(failedDir, `${name}.png`), fullPage: true }); } catch { /* page gone */ }
  }
}

// Blazor's InputText binds on "change", which fires when the field loses focus: Tab after every value.
async function typeInto(selector, value) {
  await page.locator(selector).fill(value);
  await page.locator(selector).press('Tab');
}

async function openLogin() {
  await page.goto(`${base}/login`);
  await page.locator('#username').waitFor();
}

async function submitLogin(user, secret) {
  await typeInto('#username', user);
  await typeInto('#password', secret);
  await page.locator('button[type=submit]').click();
}

// The page shows either the sign-in form or, once a session exists, the navigation bar with "Sign out".
function loginForm() { return page.locator('#username'); }
function signOutButton() { return page.getByRole('button', { name: 'Sign out' }); }

async function signInAs(user) {
  await page.goto(`${base}/login`);
  await loginForm().or(signOutButton()).first().waitFor();
  if (!(await loginForm().isVisible())) return;        // still signed in from an earlier step
  await submitLogin(user, password);
  await page.waitForURL(url => !url.pathname.startsWith('/login'));
  await page.getByRole('heading', { name: 'Dashboard' }).waitFor();
}

async function signOut() {
  if (await signOutButton().count() > 0) {
    await signOutButton().click();
    await page.waitForURL(/\/login/);
  }
}

// With short tokens a session may end between two steps: sign in again before the step if that happened.
// (Blazor Server keeps a WebSocket open, so "network idle" never comes; wait for the form or the navigation bar instead.)
async function goAsAdmin(relative) {
  await page.goto(`${base}/${relative}`);
  await loginForm().or(signOutButton()).first().waitFor();
  if (await loginForm().isVisible()) {
    await signInAs('admin');
    await page.goto(`${base}/${relative}`);
    await signOutButton().waitFor();
  }
}

async function fillShipment(values) {
  if (values.tracking !== undefined) await typeInto('#tracking-number', values.tracking);
  await typeInto('#weight', values.weight);
  await typeInto('#recipient-name', values.name);
  await typeInto('#recipient-phone', values.phone);
  await typeInto('#recipient-address', values.address);
  await typeInto('#recipient-city', values.city);
}

const valid = { weight: '1.5', name: 'Meera Kapoor', phone: '+44 20 7946 0123', address: '5 Station Road', city: 'Brightport' };

console.log(`Admin panel: ${base}   token lifetime: ${tokenMinutes} min   new shipment: ${created}`);

// ---------------------------------------------------------------- B1: sign-in and protected routes
await step('protected route redirects to the sign-in page', async () => {
  await page.goto(`${base}/shipments`);
  await page.waitForURL(/\/login\?returnUrl=/);
  await page.locator('#username').waitFor();
});

await step('b-01-login', async () => {
  await openLogin();
  await shot('b-01-login');
});

await step('b-02-login-failed', async () => {
  await openLogin();
  await submitLogin('admin', 'not-the-password');
  await page.locator('.alert', { hasText: 'Sign-in failed' }).waitFor();
  await shot('b-02-login-failed');
});

await step('b-03-dashboard', async () => {
  await signInAs('admin');
  await page.locator('.display-6').first().waitFor();
  await shot('b-03-dashboard');
});

// ---------------------------------------------------------------- B2: list, details
await step('b-04-shipment-list', async () => {
  await goAsAdmin('shipments');
  await page.locator('table a[href^="shipments/APX-"]').first().waitFor();
  await shot('b-04-shipment-list');
});

await step('b-05-list-filtered', async () => {
  await goAsAdmin('shipments');
  await page.locator('table a[href^="shipments/APX-"]').first().waitFor();
  await page.locator('#status-filter').selectOption('InTransit');
  await page.waitForTimeout(1500);
  await shot('b-05-list-filtered');
});

await step('b-06-details-with-scans', async () => {
  await goAsAdmin('shipments/APX-10000004');
  await page.getByRole('heading', { name: 'APX-10000004' }).waitFor();
  await page.getByRole('heading', { name: 'Scan history' }).waitFor();
  await page.waitForTimeout(1500);
  await shot('b-06-details-with-scans', true);
});

// ---------------------------------------------------------------- B2/B3: create with validation, edit, 409, delete
await step('b-07-create-required-fields', async () => {
  await goAsAdmin('shipments/new');
  await page.locator('#tracking-number').waitFor();
  await page.getByRole('button', { name: 'Create shipment' }).click();
  await page.locator('.validation-message').first().waitFor();
  await shot('b-07-create-required-fields', true);
});

await step('b-08-create-api-validation', async () => {
  await goAsAdmin('shipments/new');
  await page.locator('#tracking-number').waitFor();
  await fillShipment({ tracking: 'APX-1', weight: '99', name: 'Meera Kapoor', phone: 'abc', address: '5 Station Road', city: 'Brightport' });
  await page.getByRole('button', { name: 'Create shipment' }).click();
  await page.locator('.alert', { hasText: 'Some values are not valid' }).waitFor();
  await shot('b-08-create-api-validation', true);
});

await step('b-09-created', async () => {
  await goAsAdmin('shipments/new');
  await page.locator('#tracking-number').waitFor();
  await fillShipment({ tracking: created, ...valid });
  await page.getByRole('button', { name: 'Create shipment' }).click();
  await page.waitForURL(new RegExp(`/shipments/${created}$`));
  await page.locator('.alert', { hasText: 'was created' }).waitFor();
  await shot('b-09-created');
});

await step('b-10-edited', async () => {
  await goAsAdmin(`shipments/${created}/edit`);
  await page.locator('#recipient-city').waitFor();
  await page.waitForTimeout(800);                       // the form is filled from the API after the first render
  await typeInto('#recipient-city', 'Southmere');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await page.waitForURL(new RegExp(`/shipments/${created}$`));
  await page.locator('.alert', { hasText: 'was saved' }).waitFor();
  await shot('b-10-edited');
});

await step('b-11-status-409', async () => {
  await goAsAdmin(`shipments/${created}`);
  await page.locator('#new-status').waitFor();
  await page.locator('#new-status').selectOption('Delivered');
  await page.getByRole('button', { name: 'Apply' }).click();
  await page.locator('.alert', { hasText: 'This conflicts with the current state' }).waitFor();
  await shot('b-11-status-409', true);
});

await step('b-12-delete-confirm', async () => {
  await goAsAdmin(`shipments/${created}`);
  await page.getByRole('button', { name: /^Delete/ }).first().click();
  await page.locator('.modal').waitFor();
  await shot('b-12-delete-confirm');
});

await step('b-13-deleted', async () => {
  await page.locator('.modal').getByRole('button', { name: 'Delete' }).click();
  await page.waitForURL(/\/shipments$/);
  await page.locator('.alert', { hasText: 'was deleted' }).waitFor();
  await shot('b-13-deleted');
});

// ---------------------------------------------------------------- B3: not found, page not found
await step('b-14-shipment-404', async () => {
  await goAsAdmin('shipments/APX-99999999');
  await page.locator('.alert', { hasText: 'Not found' }).waitFor();
  await shot('b-14-shipment-404');
});

await step('b-15-page-not-found', async () => {
  await goAsAdmin('this-page-does-not-exist');
  await page.getByRole('heading', { name: 'Page not found' }).waitFor();
  await shot('b-15-page-not-found');
});

// ---------------------------------------------------------------- B1: sign-out, courier role (403 from the API)
await step('b-16-signed-out', async () => {
  await goAsAdmin('');
  await signOut();
  await page.locator('.alert', { hasText: 'You have signed out' }).waitFor();
  await shot('b-16-signed-out');
});

await step('b-17-courier-dashboard', async () => {
  await signInAs('courier007');
  await page.locator('.display-6').first().waitFor();
  await shot('b-17-courier-dashboard');
});

await step('b-18-courier-403', async () => {
  await page.goto(`${base}/shipments/new`);
  await page.locator('#tracking-number').waitFor();
  await fillShipment({ tracking: `APX-4${suffix}`, ...valid });
  await page.getByRole('button', { name: 'Create shipment' }).click();
  await page.locator('.alert', { hasText: 'You are not allowed to do this' }).waitFor();
  await shot('b-18-courier-403', true);
});

// ---------------------------------------------------------------- B1: token expiry (only with short tokens)
if (tokenMinutes <= 3) {
  await step('b-19-session-ends', async () => {
    await signOut();
    await signInAs('admin');
    await page.locator('text=session ends').waitFor();
    await shot('b-19-session-ends');
  });

  await step('b-20-session-expired', async () => {
    console.log(`  waiting up to ${tokenMinutes * 60 + 60} s for the session to end by itself...`);
    await page.waitForURL(/reason=expired/, { timeout: (tokenMinutes * 60 + 60) * 1000 });
    await page.locator('.alert', { hasText: 'Your session has expired' }).waitFor();
    await shot('b-20-session-expired');
  });
} else {
  results.push(`SKIPPED b-19/b-20 session expiry: tokens live ${tokenMinutes} min. Start with week6-run.ps1 -TokenMinutes 2 for these two.`);
}

await browser.close();

const report = [
  `Admin panel screenshots, ${new Date().toISOString()}`,
  `Panel: ${base}   token lifetime: ${tokenMinutes} min   shipment created and deleted: ${created}`,
  '',
  ...results
].join('\n');
writeFileSync(path.join(outDir, 'b-playwright-run.txt'), report + '\n');
console.log('');
console.log(report);
const failed = results.filter(line => line.startsWith('FAILED')).length;
process.exit(failed === 0 ? 0 : 1);
