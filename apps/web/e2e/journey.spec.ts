import { readFileSync } from 'node:fs';
import { test, expect, type Browser, type Page } from '@playwright/test';
import { mailCode, pdf, totp, watch, noAxeBasics } from './support';

/**
 * Full recruitment journey across the three roles against the live stack:
 * employer request → staff review/approval → advertisement → candidate application → interview → decision.
 * Every screen visited is checked for console errors and 5xx API responses.
 */
/** Exact label match that tolerates the visual required-field asterisk. */
const L = (text: string) => new RegExp(`^${text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\s*\\*?$`);
const run = Date.now().toString(36);
const password = 'E2e#Synthetic-2026';
const employer = { email: `employer.${run}@example.test`, name: 'مسؤول توظيف تجريبي' };
const candidate = { email: `candidate.${run}@example.test`, name: 'مرشح تجريبي' };
const org = `شركة الاختبار ${run}`;
const jobTitle = `مطوّر واجهات ${run}`;
const admin = { email: process.env.E2E_ADMIN_EMAIL ?? 'admin@alrabee.local', password: process.env.E2E_ADMIN_PASSWORD ?? '', seed: process.env.E2E_ADMIN_TOTP_SEED ?? '' };
if (!admin.password && process.env.E2E_ADMIN_FILE) Object.assign(admin, JSON.parse(readFileSync(process.env.E2E_ADMIN_FILE, 'utf8')));

test.describe.configure({ mode: 'serial' });
let staffPage: Page;
let requestId = '';
let jobId = '';

async function register(page: Page, who: { email: string; name: string }, kind: 'Candidate' | 'Employer') {
  const w = watch(page);
  await page.goto(`/register${kind === 'Employer' ? '?kind=Employer' : ''}`);
  await noAxeBasics(page);
  // Client validation: empty submit shows every required error and sends nothing.
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page.getByText('أدخل بريداً إلكترونياً صحيحاً.')).toBeVisible();
  await expect(page.getByText('كلمة المرور يجب ألا تقل عن 12 حرفاً.')).toBeVisible();
  await expect(page.getByText('يجب الموافقة على الشروط وسياسة الخصوصية.')).toBeVisible();
  await page.getByLabel(kind === 'Employer' ? 'اسم المسؤول' : 'الاسم الكامل').fill(who.name);
  await page.getByLabel(L('البريد الإلكتروني')).fill(who.email);
  await page.getByLabel(L('رقم الهاتف (اختياري)')).fill('12');
  await page.getByLabel(L('كلمة المرور')).fill(password);
  await page.getByLabel(L('تأكيد كلمة المرور')).fill(password + 'x');
  await page.getByRole('checkbox', { name: /أوافق على/ }).check();
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page.getByText('كلمتا المرور غير متطابقتين.')).toBeVisible();
  await expect(page.getByText(/أدخل رقماً يمنياً/)).toBeVisible();
  await page.getByLabel(L('رقم الهاتف (اختياري)')).fill('٧٧١ ٢٣٤ ٥٦٧'); // local number in Arabic digits
  await page.getByLabel(L('تأكيد كلمة المرور')).fill(password);
  const since = Date.now();
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page).toHaveURL(/confirm-email/);
  const code = await mailCode(who.email, since);
  // Wrong code is rejected with a clear message.
  await page.getByLabel(L('رمز التأكيد')).fill('000000');
  await page.getByLabel(L('كلمة المرور')).fill(password);
  await page.getByRole('button', { name: 'تأكيد الحساب' }).click();
  await expect(page.getByText(/الرمز غير صحيح أو منتهي الصلاحية/)).toBeVisible();
  await page.getByLabel(L('رمز التأكيد')).fill(code);
  await page.getByRole('button', { name: 'تأكيد الحساب' }).click();
  await expect(page).toHaveURL(/login\?confirmed=1/);
  await expect(page.getByText('تم تأكيد بريدك الإلكتروني')).toBeVisible();
  if (kind === 'Employer') {
    // Wrong password is refused without revealing which part was wrong (checked once to stay under the per-IP limit).
    await page.getByLabel(L('كلمة المرور')).fill('wrong-password-123');
    await page.getByRole('button', { name: 'تسجيل الدخول' }).click();
    await expect(page.getByText(/البريد الإلكتروني أو كلمة المرور غير صحيحة|محاولات كثيرة/)).toBeVisible();
  }
  await page.getByLabel(L('كلمة المرور')).fill(password);
  await page.getByRole('button', { name: 'تسجيل الدخول' }).click();
  await expect(page).toHaveURL(kind === 'Employer' ? /\/employer$/ : /\/candidate$/);
  w.assertClean();
}

async function staffLogin(browser: Browser) {
  test.skip(!admin.password || !admin.seed, 'E2E_ADMIN_FILE or E2E_ADMIN_PASSWORD/E2E_ADMIN_TOTP_SEED required');
  const ctx = await browser.newContext({ ignoreHTTPSErrors: true, locale: 'ar' });
  const page = await ctx.newPage();
  const w = watch(page);
  await page.goto('/admin');
  await expect(page).toHaveURL(/admin\/login/);
  await page.getByLabel(L('بريد العمل')).fill(admin.email);
  await page.getByLabel(L('كلمة المرور')).fill(admin.password);
  await page.getByRole('button', { name: 'متابعة' }).click();
  await page.getByLabel(L('رمز التحقق')).fill('12');
  await page.getByRole('button', { name: 'تحقق ودخول' }).click();
  await expect(page.getByText(/الرمز المكوّن من 6 أرقام/)).toBeVisible();
  // Avoid reusing a code from an earlier run inside the same 30 s step.
  const left = 30_000 - (Date.now() % 30_000);
  if (left < 5_000) await page.waitForTimeout(left + 500);
  await page.getByLabel(L('رمز التحقق')).fill(totp(admin.seed));
  await page.getByRole('button', { name: 'تحقق ودخول' }).click();
  await expect(page.getByRole('heading', { name: 'نظرة عامة' })).toBeVisible();
  w.assertClean();
  return page;
}

test('public pages render without errors', async ({ page }) => {
  const w = watch(page);
  let refreshes = 0;
  page.on('request', x => { if (x.url().endsWith('/sessions/refresh')) refreshes++; });
  const checked = page.waitForResponse(x => x.url().endsWith('/sessions/refresh'));
  await page.goto('/');
  await checked;
  for (const path of ['/', '/jobs', '/companies', '/about', '/terms', '/help', '/login', '/register', '/forgot-password', '/reset-password', '/confirm-email', '/session-expired']) {
    await page.goto(path);
    await noAxeBasics(page);
  }
  expect(refreshes).toBeLessThanOrEqual(1); // visitors must not spend the sign-in rate limit on every page
  await page.goto('/jobs/00000000-0000-0000-0000-000000000000');
  await expect(page.getByText(/غير موجود/).first()).toBeVisible();
  await page.goto('/no-such-page');
  await expect(page.getByRole('heading', { name: 'الصفحة غير موجودة' })).toBeVisible();
  // Protected areas redirect visitors to sign-in with a return path.
  await page.goto('/candidate/applications');
  await expect(page).toHaveURL(/\/login\?next=%2Fcandidate%2Fapplications/);
  await page.goto('/forgot-password');
  await page.getByRole('button', { name: 'إرسال رمز الاستعادة' }).click();
  await expect(page.getByText('أدخل بريداً إلكترونياً صحيحاً.')).toBeVisible();
  w.assertClean();
});

test('employer registers, adds organization and submits a staffing request', async ({ page }) => {
  await register(page, employer, 'Employer');
  const w = watch(page);
  await expect(page.getByText('ابدأ بإضافة بيانات جهة العمل')).toBeVisible();
  await page.goto('/employer/organization');
  await page.getByRole('button', { name: 'تسجيل جهة العمل' }).click();
  await expect(page.getByText('اسم جهة العمل مطلوب.')).toBeVisible();
  await page.getByLabel(L('اسم جهة العمل')).fill(org);
  await page.getByLabel(L('القطاع')).fill('تقنية المعلومات');
  await page.getByLabel(L('البريد المهني')).fill(`hr.${run}@example.test`);
  await page.getByLabel(L('رقم الهاتف')).fill('+967771000000');
  await page.getByLabel(L('المدينة')).selectOption('صنعاء');
  await page.getByLabel(L('الموقع الإلكتروني (اختياري)')).fill('http://insecure.example');
  await page.getByLabel(L('نبذة عن الجهة (اختياري)')).fill('شركة تجريبية لأغراض الاختبار الآلي فقط.');
  await page.getByRole('switch').check();
  await page.getByRole('button', { name: 'تسجيل جهة العمل' }).click();
  await expect(page.getByText('يجب أن يبدأ الرابط بـ https://')).toBeVisible();
  await page.getByLabel(L('الموقع الإلكتروني (اختياري)')).fill('https://example.test');
  await page.getByRole('button', { name: 'تسجيل جهة العمل' }).click();
  await expect(page.getByText('بانتظار التحقق')).toBeVisible();
  await expect(page.getByText('ستظهر في الدليل بعد التوثيق')).toBeVisible();
  await page.getByRole('button', { name: 'تعديل' }).click();
  await page.getByRole('button', { name: 'حفظ بيانات التواصل' }).click();
  await expect(page.getByText('لم يتغير شيء')).toBeVisible();

  await page.goto('/employer/requests/new');
  await page.getByRole('button', { name: 'إرسال طلب الاحتياج' }).click();
  await expect(page.getByText('المسمى المطلوب إلزامي.')).toBeVisible();
  await page.getByLabel(L('المسمى المطلوب')).fill(jobTitle);
  await page.getByLabel(L('العدد المطلوب')).fill('2');
  await page.getByLabel(L('المدينة')).selectOption('صنعاء');
  await page.getByLabel(L('نوع الدوام')).selectOption('FullTime');
  await page.getByLabel(L('نمط العمل')).selectOption('Hybrid');
  await page.getByLabel(L('المتطلبات والملاحظات')).fill('خبرة ثلاث سنوات في React وTypeScript، وإتقان العمل مع واجهات REST وكتابة الاختبارات.');
  await page.getByRole('button', { name: 'إرسال طلب الاحتياج' }).click();
  await expect(page.getByRole('heading', { name: 'تم إرسال طلبك إلى الإدارة' })).toBeVisible();
  requestId = page.url().split('/requests/')[1].split('/')[0];
  await page.getByRole('link', { name: 'عرض الطلب' }).click();
  await expect(page.getByText('تم الاستلام').first()).toBeVisible();
  // Message thread to the administration.
  await page.getByLabel(L('رسالة جديدة')).fill('هل يمكن البدء خلال أسبوعين؟');
  await page.getByRole('button', { name: 'إرسال رسالة' }).click();
  await expect(page.locator('.bubble').filter({ hasText: 'هل يمكن البدء خلال أسبوعين؟' })).toBeVisible();
  for (const path of ['/employer', '/employer/requests', '/employer/messages', '/employer/notifications', '/account', '/account/notifications', '/account/privacy']) {
    await page.goto(path); await noAxeBasics(page);
  }
  // Employers cannot open candidate areas.
  await page.goto('/candidate');
  await expect(page.getByText('لا تملك صلاحية الوصول')).toBeVisible();
  w.assertClean();
});

test('staff verifies the organization, reviews, approves and publishes', async ({ browser }) => {
  staffPage = await staffLogin(browser);
  const page = staffPage;
  const w = watch(page);
  await page.goto('/admin/verifications');
  const card = page.locator('.record').filter({ hasText: org });
  await card.getByRole('button', { name: 'توثيق' }).click();
  await page.getByRole('dialog').getByLabel(L('السبب')).fill('تم التحقق من السجل التجاري');
  await page.getByRole('dialog').getByRole('button', { name: 'توثيق' }).click();
  await expect(card).toHaveCount(0);

  await page.goto(`/admin/staffing/${requestId}`);
  await expect(page.locator('.bubble').filter({ hasText: 'هل يمكن البدء خلال أسبوعين؟' })).toBeVisible();
  await page.getByRole('button', { name: 'بدء المراجعة' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByRole('button', { name: 'بدء المراجعة' })).toBeDisabled();
  await dialog.getByLabel(L('ملاحظة')).fill('بدء المراجعة');
  await dialog.getByRole('button', { name: 'بدء المراجعة' }).click();
  await expect(page.getByText('قيد المراجعة').first()).toBeVisible();
  await page.getByRole('button', { name: 'اعتماد الاحتياج' }).click();
  await dialog.getByLabel(L('سبب الاعتماد')).fill('المتطلبات واضحة');
  await dialog.getByRole('button', { name: 'اعتماد الاحتياج' }).click();
  await page.getByRole('link', { name: 'إعداد إعلان' }).click();

  await expect(page.getByLabel(L('عنوان الإعلان'))).toHaveValue(jobTitle);
  await page.getByLabel(L('التصنيف')).selectOption('تقنية');
  await page.getByLabel(L('الحد الأدنى لسنوات الخبرة')).fill('3');
  await page.getByRole('button', { name: 'حفظ كمسودة' }).click();
  await page.waitForURL(/\/admin\/jobs\/[0-9a-f-]{36}$/);
  await expect(page.getByText('مسودة').first()).toBeVisible();
  jobId = page.url().split('/admin/jobs/')[1];
  await page.getByRole('button', { name: 'إرسال للنشر' }).click();
  await dialog.getByLabel(L('السبب')).fill('جاهز للنشر');
  await dialog.getByRole('button', { name: 'إرسال للنشر' }).click();
  await page.getByRole('button', { name: 'نشر الإعلان' }).click();
  await dialog.getByLabel(L('السبب')).fill('معتمد');
  await dialog.getByRole('button', { name: 'نشر الإعلان' }).click();
  await expect(page.getByText('منشور').first()).toBeVisible();
  w.assertClean();
});

test('candidate finds the job, builds a profile, uploads a CV and applies', async ({ page }) => {
  await register(page, candidate, 'Candidate');
  const w = watch(page);
  await page.goto('/candidate/profile');
  await page.getByLabel(L('المسمى المهني')).fill('مطوّر واجهات أمامية');
  await page.getByLabel(L('المدينة')).selectOption('صنعاء');
  await page.getByLabel(L('نبذة مهنية')).fill('خبرة في بناء تطبيقات ويب سريعة ومتاحة.');
  await page.getByRole('button', { name: 'حفظ التغييرات' }).click();
  await expect(page.getByText('تم حفظ الملف المهني')).toBeVisible();
  await page.getByRole('link', { name: 'الخبرات' }).click();
  await page.getByRole('button', { name: '+ إضافة' }).click();
  await page.getByLabel(L('تاريخ النهاية')).fill('2000-01-01');
  await page.getByRole('button', { name: 'حفظ', exact: true }).click();
  await expect(page.getByText('هذا الحقل مطلوب.').first()).toBeVisible();
  await page.getByLabel(L('المسمى الوظيفي')).fill('مطوّر');
  await page.getByLabel(L('جهة العمل')).fill('شركة سابقة');
  await page.getByLabel(L('تاريخ البداية')).fill('2021-01-01');
  await page.getByLabel(L('تاريخ النهاية')).fill('2020-01-01');
  await page.getByRole('button', { name: 'حفظ', exact: true }).click();
  await expect(page.getByText(/تاريخ النهاية يجب أن يكون بعد البداية/)).toBeVisible();
  await page.getByLabel(L('تاريخ النهاية')).fill('');
  await page.getByRole('button', { name: 'حفظ', exact: true }).click();
  await expect(page.locator('.record').filter({ hasText: 'شركة سابقة' })).toBeVisible();
  await page.getByRole('link', { name: 'المهارات والتفضيلات' }).click();
  await page.getByLabel(L('مهارة جديدة')).fill('React'); await page.keyboard.press('Enter');
  await page.getByLabel(L('مهارة جديدة')).fill('react'); await page.keyboard.press('Enter');
  await expect(page.getByText('المهارة مضافة مسبقاً.')).toBeVisible();
  await page.getByRole('button', { name: 'حفظ المهارات والتفضيلات' }).click();
  await expect(page.getByText('تم حفظ الملف المهني')).toBeVisible();

  await page.goto('/jobs');
  await page.getByRole('search').getByLabel(L('المسمى الوظيفي')).fill(run);
  await page.keyboard.press('Enter');
  await page.getByRole('link', { name: new RegExp(jobTitle) }).first().click();
  await expect(page.getByRole('heading', { name: jobTitle })).toBeVisible();
  await expect(page.getByText(org)).toHaveCount(0); // employer stays confidential
  await page.getByRole('button', { name: 'حفظ الوظيفة' }).click();
  await expect(page.getByRole('button', { name: /محفوظة/ })).toBeVisible();
  await page.getByRole('link', { name: 'قدّم الآن' }).click();

  await page.getByRole('button', { name: 'إرسال الطلب' }).click();
  await expect(page.getByText('اختر سيرة ذاتية جاهزة أو ارفع سيرة جديدة.')).toBeVisible();
  await expect(page.getByText('الموافقة مطلوبة لإرسال الطلب.')).toBeVisible();
  await expect(page.getByRole('checkbox', { name: /أوافق على الاحتفاظ/ })).not.toBeChecked();
  await page.getByLabel(L('رفع سيرة ذاتية PDF')).setInputFiles({ name: 'not-a-cv.txt', mimeType: 'text/plain', buffer: Buffer.from('hello') });
  await expect(page.getByText('يُقبل ملف PDF فقط.')).toBeVisible();
  await page.getByLabel(L('رفع سيرة ذاتية PDF')).setInputFiles({ name: 'renamed.pdf', mimeType: 'application/pdf', buffer: Buffer.from('not a pdf at all') });
  await expect(page.getByText(/محتوى الملف ليس PDF صالحاً/)).toBeVisible();
  await page.getByLabel(L('رفع سيرة ذاتية PDF')).setInputFiles({ name: 'synthetic-cv.pdf', mimeType: 'application/pdf', buffer: pdf() });
  await expect(page.getByRole('radio', { name: /synthetic-cv\.pdf/ })).toBeChecked();
  await page.getByLabel(/رسالة تعريفية/).fill('أتطلع للانضمام إلى فريقكم.');
  await page.getByRole('checkbox', { name: /أوافق على الاحتفاظ/ }).check();
  await page.getByRole('button', { name: 'إرسال الطلب' }).click();
  await expect(page.getByRole('heading', { name: 'تم إرسال طلبك بنجاح' })).toBeVisible();
  await page.getByRole('link', { name: 'متابعة طلباتي' }).click();
  await expect(page.getByText('تم استلام الطلب').first()).toBeVisible();

  // One application per job: the advertisement and the form both point to the existing application.
  await page.goto(`/jobs/${jobId}`);
  await expect(page.getByText('سبق أن قدّمت على هذه الوظيفة.')).toBeVisible();
  await expect(page.getByRole('link', { name: 'قدّم الآن' })).toHaveCount(0);
  await page.goto(`/jobs/${jobId}/apply`);
  await expect(page.getByRole('heading', { name: 'سبق أن قدّمت على هذه الوظيفة' })).toBeVisible();

  await page.goto(`/jobs/${jobId}/report`);
  await page.getByRole('button', { name: 'إرسال البلاغ' }).click();
  await expect(page.getByText('اختر سبب البلاغ.')).toBeVisible();
  await page.getByRole('radio', { name: 'معلومات مضللة' }).check();
  await page.getByLabel(L('التفاصيل')).fill(`بلاغ تجريبي من الاختبار الآلي ${run}.`);
  await page.getByRole('button', { name: 'إرسال البلاغ' }).click();
  await expect(page.getByRole('heading', { name: 'تم استلام بلاغك' })).toBeVisible();

  for (const path of ['/candidate', '/candidate/applications', '/candidate/interviews', '/candidate/saved', '/candidate/notifications', '/candidate/cvs', '/account', '/account/privacy']) {
    await page.goto(path); await noAxeBasics(page);
  }
  w.assertClean();
});

test('staff moves the application to interview, candidate confirms, staff accepts', async ({ browser }) => {
  const page = staffPage;
  const w = watch(page);
  await page.goto(`/admin/jobs/${jobId}/candidates`);
  await page.getByRole('link', { name: 'فتح الملف' }).first().click();
  await expect(page.getByRole('heading', { name: candidate.name })).toBeVisible();
  await expect(page.getByText('أتطلع للانضمام إلى فريقكم.')).toBeVisible();
  await expect(page.getByText('تُضاف التقييمات خلال مرحلتي المراجعة والمقابلة.')).toBeVisible();
  const dialog = page.getByRole('dialog');
  const decide = async (button: string, reason: string) => {
    await page.getByRole('button', { name: button }).click();
    await dialog.getByLabel(L('السبب')).fill(reason);
    await dialog.getByRole('button', { name: button }).click();
    await expect(dialog).toBeHidden();
  };
  await decide('بدء المراجعة', 'فرز أولي');
  await page.getByLabel(L('ملاحظة تقييم')).fill('مرشح مناسب تقنياً');
  await page.getByRole('button', { name: 'إضافة تقييم' }).click();
  await expect(page.locator('.bubble').filter({ hasText: 'مرشح مناسب تقنياً' })).toBeVisible();
  await decide('نقل لمرحلة المقابلة', 'اجتاز الفرز');
  await page.getByRole('button', { name: 'جدولة مقابلة' }).click();
  await page.getByRole('button', { name: 'إرسال الدعوة' }).click();
  await expect(page.getByText(/اكتب تعليمات الحضور/)).toBeVisible();
  await page.getByLabel(L('تعليمات للمرشح')).fill('رابط الاجتماع يُرسل قبل الموعد بساعة.');
  await page.getByRole('button', { name: 'إرسال الدعوة' }).click();
  await expect(page.getByText('بانتظار رد المرشح')).toBeVisible();

  const ctx = await browser.newContext({ ignoreHTTPSErrors: true, locale: 'ar' });
  const cand = await ctx.newPage();
  await cand.goto('/login');
  await cand.getByLabel(L('البريد الإلكتروني')).fill(candidate.email);
  await cand.getByLabel(L('كلمة المرور')).fill(password);
  await cand.getByRole('button', { name: 'تسجيل الدخول' }).click();
  await expect(cand).toHaveURL(/\/candidate$/);
  await cand.goto('/candidate/interviews');
  await cand.getByRole('button', { name: 'تأكيد الحضور' }).click();
  await cand.getByRole('dialog').getByRole('button', { name: 'تأكيد الحضور' }).click();
  await expect(cand.getByText('مؤكدة').first()).toBeVisible();
  await cand.goto('/candidate/notifications');
  await expect(cand.getByText('دعوة مقابلة').first()).toBeVisible();

  await page.reload();
  await page.getByRole('button', { name: 'قبول المرشح' }).click();
  await dialog.getByLabel(L('السبب')).fill('اجتاز المقابلة');
  await dialog.getByRole('button', { name: 'قبول المرشح' }).click();
  await expect(page.getByText('مقبول').first()).toBeVisible();
  await cand.goto('/candidate/applications');
  await cand.getByText(jobTitle).click();
  await expect(cand.getByText('تهانينا!')).toBeVisible();
  await ctx.close();
  w.assertClean();
});

test('every administration screen loads and its actions are reachable', async () => {
  const page = staffPage;
  const w = watch(page);
  for (const path of ['/admin', '/admin/staffing', '/admin/jobs', '/admin/applications', '/admin/interviews', '/admin/messages', '/admin/users', '/admin/organizations',
    '/admin/verifications', '/admin/reports', '/admin/staff', '/admin/audit', '/admin/stats', '/admin/privacy', '/admin/settings', '/admin/health', '/admin/me']) {
    await page.goto(path); await noAxeBasics(page);
  }
  await page.goto('/admin/reports');
  await page.locator('.record').filter({ hasText: run }).getByRole('button', { name: 'رفض البلاغ' }).click();
  await page.getByRole('dialog').getByLabel(L('السبب')).fill('بلاغ اختباري');
  await page.getByRole('dialog').getByRole('button', { name: 'رفض البلاغ' }).click();
  await page.goto('/admin/users');
  await page.getByLabel(L('بحث')).fill(candidate.email);
  await page.getByRole('button', { name: 'بحث' }).click();
  await page.getByRole('link', { name: 'التفاصيل' }).first().click();
  await expect(page.getByText(candidate.email)).toBeVisible();
  await page.goto('/admin/audit');
  await expect(page.locator('tbody tr').first()).toBeVisible();
  w.assertClean();
});
