import { api, req, type Schemas } from './api/client';

export type OwnApplication = Schemas['CandidateApplicationItem'];

/** The candidate's own application for a job, if any. A job accepts one application per candidate, even after withdrawal. */
export async function applicationFor(jobId: string): Promise<OwnApplication | null> {
  let at: { createdAt: string; id: string } | null = null;
  for (let i = 0; i < 10; i++) {
    const p: Schemas['CandidateApplicationPage'] = await req(() => api.GET('/api/v1/web/candidate/applications', { params: { query: { limit: 50, beforeCreatedAt: at?.createdAt, beforeId: at?.id } } }));
    const found = p.items.find(a => a.jobId === jobId);
    if (found) return found;
    if (!p.next) return null;
    at = p.next;
  }
  return null;
}
