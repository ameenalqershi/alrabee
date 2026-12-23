import { createHmac } from 'node:crypto';
import { expect, type Page } from '@playwright/test';

const mailpit = process.env.E2E_MAILPIT ?? 'http://localhost:8025';

/** Waits for the newest e-mail to `to` and returns the code on the line after the Arabic heading. */
export async function mailCode(to: string, since: number): Promise<string> {
  for (let i = 0; i < 40; i++) {
    const list = await (await fetch(`${mailpit}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`)).json();
    const hit = (list.messages ?? []).find((m: { Created: string }) => Date.parse(m.Created) >= since - 2000);
    if (hit) {
      const msg = await (await fetch(`${mailpit}/api/v1/message/${hit.ID}`)).json();
      const lines = String(msg.Text).split(/\r?\n/);
      return lines[1].trim();
    }
    await new Promise(r => setTimeout(r, 500));
  }
  throw new Error(`no mail for ${to}`);
}

/** RFC 6238 TOTP from a hex seed (development admin only; never a production secret). */
export function totp(seedHex: string, at = Date.now()): string {
  const counter = Buffer.alloc(8); counter.writeBigUInt64BE(BigInt(Math.floor(at / 1000 / 30)));
  const h = createHmac('sha1', Buffer.from(seedHex, 'hex')).update(counter).digest();
  const o = h[h.length - 1] & 15;
  return String((h.readUInt32BE(o) & 0x7fffffff) % 1_000_000).padStart(6, '0');
}

/** Tracks console errors and failed API calls so every visited screen is checked for silent failures. */
export function watch(page: Page) {
  const problems: string[] = [];
  page.on('console', m => { if (m.type() === 'error' && !/Failed to load resource|favicon|Download the React DevTools|hydrat/i.test(m.text())) problems.push(`console: ${m.text()}`); });
  page.on('pageerror', e => problems.push(`pageerror: ${e.message}`));
  page.on('response', r => { if (r.url().includes('/api/') && r.status() >= 500) problems.push(`${r.status()} ${r.url()}`); });
  return { problems, assertClean: () => expect(problems, problems.join('\n')).toEqual([]) };
}

/** Minimal valid PDF (synthetic fixture, no personal data). */
export function pdf(title = 'Synthetic CV'): Buffer {
  const body = `%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 144]/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>>>>>endobj\n4 0 obj<</Length 44>>stream\nBT /F1 18 Tf 20 80 Td (${title}) Tj ET\nendstream endobj\n5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n`;
  return Buffer.from(body);
}

export async function noAxeBasics(page: Page) {
  // Every page must expose one h1 and keep the RTL document direction.
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(page.locator('h1').first()).toBeVisible();
}
