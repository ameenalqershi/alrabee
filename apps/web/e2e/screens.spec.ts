import { mkdirSync, readFileSync } from 'node:fs';
import { test, type Page } from '@playwright/test';
import { totp } from './support';

/** Captures reference screenshots of the main screens (desktop and phone) for review. Run with E2E_SHOTS=dir. */
const dir = process.env.E2E_SHOTS;
test.skip(!dir, 'E2E_SHOTS not set');

async function shoot(page: Page, name: string, path: string) {
  await page.goto(path);
  await page.waitForTimeout(1500);
  await page.screenshot({ path: `${dir}/${name}.png`, fullPage: true });
}

test('public and admin screens', async ({ browser }) => {
  test.setTimeout(300_000);
  mkdirSync(dir!, { recursive: true });
  const desk = await browser.newPage({ viewport: { width: 1280, height: 800 }, deviceScaleFactor: 1, ignoreHTTPSErrors: true });
  for (const [n, p] of [['01-home', '/'], ['02-jobs', '/jobs'], ['03-companies', '/companies'], ['04-login', '/login'], ['05-register', '/register']]) await shoot(desk, n, p);
  const firstJob = await desk.goto('/jobs').then(() => desk.locator('a.job-card').first().getAttribute('href'));
  if (firstJob) await shoot(desk, '06-job-detail', firstJob);
  const phone = await browser.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1, ignoreHTTPSErrors: true, isMobile: true });
  for (const [n, p] of [['m1-home', '/'], ['m2-jobs', '/jobs']]) await shoot(phone, n, p);
  if (firstJob) await shoot(phone, 'm3-job-detail', firstJob);

  const admin = JSON.parse(readFileSync(process.env.E2E_ADMIN_FILE!, 'utf8'));
  await desk.goto('/admin/login');
  await desk.getByLabel(/^بريد العمل/).fill(admin.email);
  await desk.getByLabel(/^كلمة المرور/).fill(admin.password);
  await desk.getByRole('button', { name: 'متابعة' }).click();
  await desk.screenshot({ path: `${dir}/20-admin-2fa.png` });
  const left = 30_000 - (Date.now() % 30_000); if (left < 5000) await desk.waitForTimeout(left + 500);
  await desk.getByLabel(/^رمز التحقق/).fill(totp(admin.seed));
  await desk.getByRole('button', { name: 'تحقق ودخول' }).click();
  await desk.waitForURL(/\/admin$/);
  for (const [n, p] of [['21-admin-home', '/admin'], ['22-staffing', '/admin/staffing?status=all'], ['23-jobs', '/admin/jobs'], ['24-users', '/admin/users'], ['25-stats', '/admin/stats'], ['26-staff', '/admin/staff'], ['27-audit', '/admin/audit'], ['28-health', '/admin/health']]) await shoot(desk, n, p);
  const jobHref = await desk.goto('/admin/jobs').then(() => desk.getByRole('link', { name: 'المتقدمون' }).first().getAttribute('href'));
  if (jobHref) {
    await shoot(desk, '29-candidates', jobHref);
    const cand = await desk.getByRole('link', { name: 'فتح الملف' }).first().getAttribute('href');
    if (cand) await shoot(desk, '30-candidate-file', cand);
  }
});
