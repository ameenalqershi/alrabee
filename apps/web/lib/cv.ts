'use client';
import { ApiError, raw, type Schemas } from './api/client';

export const MAX_CV_BYTES = 5 * 1024 * 1024;

export async function checkPdf(file: File): Promise<string | null> {
  if (file.type && file.type !== 'application/pdf') return 'يُقبل ملف PDF فقط.';
  if (!file.name.toLowerCase().endsWith('.pdf')) return 'يجب أن ينتهي اسم الملف بـ ‎.pdf';
  if (file.size === 0) return 'الملف فارغ.';
  if (file.size > MAX_CV_BYTES) return 'حجم الملف يتجاوز 5 ميجابايت.';
  if (await file.slice(0, 5).text() !== '%PDF-') return 'محتوى الملف ليس PDF صالحاً حتى لو انتهى اسمه بـ ‎.pdf. صدّر السيرة كملف PDF وأعد رفعها.';
  return null;
}

/** Uploads (or replaces) a CV as raw application/pdf with X-File-Name, as the contract requires. */
export async function uploadCv(file: File, replaceId?: string): Promise<Schemas['CvMetadata']> {
  const res = await raw(replaceId ? `/api/v1/web/candidate/cvs/${replaceId}` : '/api/v1/web/candidate/cvs', {
    method: replaceId ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/pdf', 'X-File-Name': encodeURIComponent(file.name.slice(0, 120)) },
    body: file,
  });
  if (!res.ok) throw new ApiError(res.status, await res.json().catch(() => undefined));
  return res.json();
}

export async function downloadOwnCv(id: string, name: string) {
  const res = await raw(`/api/v1/web/candidate/cvs/${id}/download`);
  if (!res.ok) throw new ApiError(res.status);
  const url = URL.createObjectURL(await res.blob());
  const a = Object.assign(document.createElement('a'), { href: url, download: name || 'cv.pdf' });
  document.body.append(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
}
export const size = (b: number) => (b > 1024 * 1024 ? `${(b / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(b / 1024))} KB`);
