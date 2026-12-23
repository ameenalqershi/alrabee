import Link from 'next/link';
import { jobMeta, categories } from '@/lib/format';
import type { components } from '@/lib/api/schema';

type Job = components['schemas']['PublicJobSummary'];

/** Design symbol 1:8 "Card / Job". Employer identity is withheld on public advertisements by policy. */
export function JobCard({ job }: { job: Job }) {
  return (
    <Link href={`/jobs/${job.id}`} className="job-card">
      <h3>{job.title}</h3>
      <span className="org">{job.category ?? 'وظيفة عبر الربيع'}</span>
      <span className="meta">{jobMeta(job)}</span>
      <span className="more">عرض التفاصيل ←</span>
    </Link>
  );
}

export function CategoryChips({ active }: { active?: string }) {
  return (
    <div className="chips" role="list">
      {categories.slice(0, 5).map(c => (
        <Link key={c} role="listitem" className={`chip ${active === c ? 'on' : ''}`} style={{ flex: 1 }} href={`/jobs?category=${encodeURIComponent(c)}`}>{c}</Link>
      ))}
    </div>
  );
}
