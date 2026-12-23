import Link from 'next/link';
import { notFound } from 'next/navigation';
import type { Metadata } from 'next';
import { publicGet, type PublicJobDetail } from '@/lib/server';
import { date, jobMeta, isUuid } from '@/lib/format';
import JobActions from './actions';

export const dynamic = 'force-dynamic';

async function load(id: string) {
  if (!isUuid(id)) return null;
  return publicGet<PublicJobDetail>(`/api/v1/jobs/${id}`);
}

export async function generateMetadata({ params }: { params: Promise<{ id: string }> }): Promise<Metadata> {
  const job = await load((await params).id).catch(() => null);
  return job ? { title: job.title, description: job.description.slice(0, 160), alternates: { canonical: job.canonicalPath } } : { title: 'وظيفة غير متاحة' };
}

/** Splits staff-authored plain text into paragraphs and bullet lists without interpreting HTML. */
function Body({ text }: { text: string }) {
  const blocks = text.split(/\n{2,}/).map(b => b.trim()).filter(Boolean);
  return (
    <div className="stack" style={{ gap: 14 }}>
      {blocks.map((b, i) => {
        const lines = b.split('\n').map(l => l.trim()).filter(Boolean);
        const bullets = lines.every(l => /^[-•*·]\s?/.test(l));
        return bullets
          ? <ul key={i} style={{ margin: 0, paddingInlineStart: 22, lineHeight: 2 }}>{lines.map((l, j) => <li key={j}>{l.replace(/^[-•*·]\s?/, '')}</li>)}</ul>
          : <p key={i} className="pre" style={{ lineHeight: 1.9 }}>{b}</p>;
      })}
    </div>
  );
}

export default async function JobDetail({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const job = await load(id);
  if (!job) notFound();
  const jsonLd = JSON.stringify(job.structuredData).replace(/</g, '\\u003c');
  return (
    <>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonLd }} />
      <Link href="/jobs" className="btn link small">→ العودة إلى الوظائف</Link>
      <div className="page-head">
        <div className="titles">
          <h1>{job.title}</h1>
          <p>{[job.category, jobMeta(job)].filter(Boolean).join(' · ')}</p>
        </div>
      </div>
      <div className="filters-layout">
        <article className="card stack" style={{ gap: 28 }}>
          <section><h2 className="section-head">عن الوظيفة</h2><Body text={job.description} /></section>
          <section>
            <h2 className="section-head">تفاصيل الإعلان</h2>
            <dl className="kv">
              <dt>المدينة</dt><dd>{job.city}</dd>
              <dt>نوع الدوام</dt><dd>{jobMeta({ employmentType: job.employmentType })}</dd>
              {job.workMode && <><dt>طريقة العمل</dt><dd>{jobMeta({ workMode: job.workMode, city: job.city }).split(' · ')[0]}</dd></>}
              {job.category && <><dt>المجال</dt><dd>{job.category}</dd></>}
              <dt>الخبرة المطلوبة</dt><dd>{job.minimumExperienceYears == null ? 'غير محددة' : job.minimumExperienceYears === 0 ? 'بدون خبرة' : `${job.minimumExperienceYears} سنوات على الأقل`}</dd>
              <dt>تاريخ النشر</dt><dd>{date(job.publishedAt)}</dd>
              <dt>جهة العمل</dt><dd>تُدار هذه الوظيفة مركزياً عبر إدارة الربيع، ويُحفظ اسم الجهة سرياً حتى مرحلة المقابلة.</dd>
            </dl>
          </section>
        </article>
        <aside className="card filters stack" aria-label="التقديم">
          <h2>فرصتك تبدأ الآن</h2>
          <p className="muted">{job.expiresAt ? `التقديم متاح حتى ${date(job.expiresAt)}` : 'التقديم متاح حتى إغلاق الإعلان'}</p>
          <JobActions jobId={job.id} title={job.title} />
        </aside>
      </div>
    </>
  );
}
