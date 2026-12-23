'use client';
import Link from 'next/link';
import { createContext, useCallback, useContext, useEffect, useId, useRef, useState, type ReactNode, type InputHTMLAttributes, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react';
import { ApiError } from '@/lib/api/client';
import { errorText } from '@/lib/hooks';
import type { Label } from '@/lib/format';

export function Badge({ label, children, tone }: { label?: Label; children?: ReactNode; tone?: string }) {
  const t = tone ?? label?.tone ?? '';
  return <span className={`badge ${t}`}>{children ?? label?.text}</span>;
}

export function StatusBadge({ map, value }: { map: Record<string, Label>; value?: string | null }) {
  if (!value) return null;
  return <Badge label={map[value] ?? { text: value, tone: '' }} />;
}

export function PageHead({ title, subtitle, actions }: { title: ReactNode; subtitle?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="page-head">
      <div className="titles">
        <h1>{title}</h1>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {actions && <div className="row">{actions}</div>}
    </div>
  );
}

export function Loading({ rows = 3, label = 'جارٍ التحميل…' }: { rows?: number; label?: string }) {
  return (
    <div className="stack" role="status" aria-live="polite" aria-label={label}>
      {Array.from({ length: rows }).map((_, i) => <div key={i} className="skeleton" style={{ height: 76 }} />)}
      <span className="sr-only">{label}</span>
    </div>
  );
}

export function Empty({ title, text, action, icon = '!' }: { title: string; text?: string; action?: ReactNode; icon?: string }) {
  return (
    <div className="state" role="status">
      <div className="icon">{icon}</div>
      <h1>{title}</h1>
      {text && <p>{text}</p>}
      {action && <div className="row">{action}</div>}
    </div>
  );
}

/** Uniform failure rendering: maps API status to the shared S08/S09/S10/S13 states. */
export function Failure({ error, retry, signInHref = '/login' }: { error: unknown; retry?: () => void; signInHref?: string }) {
  const status = error instanceof ApiError ? error.status : -1;
  if (status === 401) return <Empty icon="⏱" title="انتهت الجلسة" text="لحماية حسابك انتهت جلستك. سجّل الدخول مرة أخرى للمتابعة." action={<Link className="btn" href={signInHref}>تسجيل الدخول</Link>} />;
  if (status === 403) return <Empty icon="⛔" title="لا تملك صلاحية الوصول" text="هذه الصفحة غير متاحة لحسابك أو لصلاحياتك الحالية." action={<Link className="btn ghost" href="/">العودة إلى الرئيسية</Link>} />;
  if (status === 404) return <Empty icon="?" title="غير موجود" text="العنصر المطلوب غير موجود أو لم يعد متاحاً." action={<Link className="btn ghost" href="/">العودة إلى الرئيسية</Link>} />;
  if (status === 0) return <Empty icon="⚡" title="انقطاع الاتصال" text="تعذر الوصول إلى خوادم الربيع. تحقق من اتصالك ثم أعد المحاولة." action={retry && <button className="btn" onClick={retry}>إعادة المحاولة</button>} />;
  return <Empty icon="!" title="حدث خطأ غير متوقع" text={errorText(error)} action={retry && <button className="btn" onClick={retry}>إعادة المحاولة</button>} />;
}

export function Alert({ tone = 'error', children }: { tone?: 'error' | 'ok' | 'info' | 'warn'; children: ReactNode }) {
  if (!children) return null;
  return <div className={`alert ${tone}`} role={tone === 'error' ? 'alert' : 'status'}>{children}</div>;
}

type FieldProps = { label: string; hint?: ReactNode; error?: string; children?: ReactNode; id?: string; required?: boolean };
export function Field({ label, hint, error, children, id, required }: FieldProps) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}{required && <span aria-hidden="true" style={{ color: 'var(--danger)' }}> *</span>}</label>
      {children}
      {hint && <span className="hint" id={id ? id + '-hint' : undefined}>{hint}</span>}
      {error && <span className="error" id={id ? id + '-error' : undefined}>{error}</span>}
    </div>
  );
}

export function TextInput({ label, hint, error, required, ...rest }: Omit<FieldProps, 'children'> & InputHTMLAttributes<HTMLInputElement>) {
  const auto = useId(); const id = rest.id ?? auto;
  return (
    <Field label={label} hint={hint} error={error} id={id} required={required}>
      <input className="input" {...rest} id={id} required={required} aria-invalid={!!error || undefined}
        aria-describedby={[hint && id + '-hint', error && id + '-error'].filter(Boolean).join(' ') || undefined} />
    </Field>
  );
}

export function TextArea({ label, hint, error, required, maxLength, ...rest }: Omit<FieldProps, 'children'> & TextareaHTMLAttributes<HTMLTextAreaElement>) {
  const auto = useId(); const id = rest.id ?? auto;
  const length = typeof rest.value === 'string' ? rest.value.length : undefined;
  return (
    <Field label={label} error={error} id={id} required={required}
      hint={<>{hint}{maxLength && length != null && <span className="counter" style={{ display: 'block' }}>{length} / {maxLength}</span>}</>}>
      <textarea className="textarea" {...rest} id={id} required={required} maxLength={maxLength} aria-invalid={!!error || undefined} />
    </Field>
  );
}

export function Select({ label, hint, error, required, options, placeholder, ...rest }: Omit<FieldProps, 'children'> & SelectHTMLAttributes<HTMLSelectElement> & { options: [string, string][]; placeholder?: string }) {
  const auto = useId(); const id = rest.id ?? auto;
  return (
    <Field label={label} hint={hint} error={error} id={id} required={required}>
      <select className="select" {...rest} id={id} required={required} aria-invalid={!!error || undefined}>
        {placeholder !== undefined && <option value="">{placeholder}</option>}
        {options.map(([v, t]) => <option key={v} value={v}>{t}</option>)}
      </select>
    </Field>
  );
}

export function Submit({ pending, children, className = 'btn', disabled }: { pending?: boolean; children: ReactNode; className?: string; disabled?: boolean }) {
  return (
    <button type="submit" className={className} disabled={pending || disabled} aria-busy={pending || undefined}>
      {pending && <span className="spinner" aria-hidden="true" />}{children}
    </button>
  );
}

export function LoadMore({ hasMore, loading, onClick, count, noun = 'سجلات' }: { hasMore: boolean; loading: boolean; onClick: () => void; count: number; noun?: string }) {
  return (
    <div className="table-foot">
      <span>عرض {count} {noun}</span>
      {hasMore && <button className="btn ghost sm" onClick={onClick} disabled={loading}>{loading && <span className="spinner" />}عرض المزيد</button>}
    </div>
  );
}

/** S12 — confirmation dialog with optional required reason (for audited administrative decisions). */
export function Confirm({ open, title, text, confirmLabel = 'تأكيد', danger, reason, reasonLabel = 'السبب', onCancel, onConfirm, pending, error }: {
  open: boolean; title: string; text?: ReactNode; confirmLabel?: string; danger?: boolean; reason?: boolean; reasonLabel?: string;
  onCancel: () => void; onConfirm: (reason: string) => void; pending?: boolean; error?: string;
}) {
  const [value, setValue] = useState('');
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => { if (open) { setValue(''); setTimeout(() => ref.current?.querySelector<HTMLElement>('textarea,button')?.focus(), 0); } }, [open]);
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape' && !pending) onCancel(); };
    window.addEventListener('keydown', onKey); return () => window.removeEventListener('keydown', onKey);
  }, [open, pending, onCancel]);
  if (!open) return null;
  const invalid = reason && value.trim().length < 3;
  return (
    <div className="dialog-backdrop" onMouseDown={e => { if (e.target === e.currentTarget && !pending) onCancel(); }}>
      <div className="dialog" role="dialog" aria-modal="true" aria-labelledby="confirm-title" ref={ref}>
        <h2 id="confirm-title">{title}</h2>
        {text && <div className="muted">{text}</div>}
        {reason && <div className="mt-16"><TextArea label={reasonLabel} value={value} onChange={e => setValue(e.target.value)} maxLength={1000} required
          hint="يُسجَّل السبب في سجل القرارات والتدقيق." /></div>}
        {error && <div className="mt-16"><Alert>{error}</Alert></div>}
        <div className="form-actions">
          <button className={danger ? 'btn danger' : 'btn'} disabled={pending || invalid} onClick={() => onConfirm(value.trim())}>
            {pending && <span className="spinner" />}{confirmLabel}
          </button>
          <button className="btn ghost" onClick={onCancel} disabled={pending}>إلغاء</button>
        </div>
      </div>
    </div>
  );
}

type Toast = { id: number; text: string; tone?: 'error' };
const ToastCtx = createContext<(text: string, tone?: 'error') => void>(() => {});
export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<Toast[]>([]);
  const push = useCallback((text: string, tone?: 'error') => {
    const id = Date.now() + Math.random();
    setItems(x => [...x, { id, text, tone }]);
    setTimeout(() => setItems(x => x.filter(t => t.id !== id)), 4500);
  }, []);
  return (
    <ToastCtx.Provider value={push}>
      {children}
      <div className="toast-zone" aria-live="polite">{items.map(t => <div key={t.id} className={`toast ${t.tone ?? ''}`}>{t.text}</div>)}</div>
    </ToastCtx.Provider>
  );
}
export const useToast = () => useContext(ToastCtx);

export function RecordCard({ title, meta, tag, active, children, href }: { title: ReactNode; meta?: ReactNode; tag?: ReactNode; active?: boolean; children?: ReactNode; href?: string }) {
  const body = (
    <div className={`record ${active ? 'active' : ''}`}>
      <div className="body">
        <h3>{title}</h3>
        {meta && <div className="meta">{meta}</div>}
        {tag && <div className="tag">{tag}</div>}
        {children}
      </div>
    </div>
  );
  return href ? <Link href={href} style={{ display: 'block' }}>{body}</Link> : body;
}

export function Stat({ label, value, href }: { label: string; value: ReactNode; href?: string }) {
  const inner = <><div className="label">{label}</div><div className="value">{value}</div></>;
  return href ? <Link href={href} className="stat link">{inner}</Link> : <div className="stat">{inner}</div>;
}

export function Back({ href, children = 'رجوع' }: { href: string; children?: ReactNode }) {
  return <Link href={href} className="btn link small" style={{ marginBottom: 8 }}>→ {children}</Link>;
}

export type TimelineEntry = { key: string; title: ReactNode; at?: string | null; note?: ReactNode; tone?: string };
/** Vertical status history (designs 1:290, A28, R06). Newest first. */
export function Timeline({ items, empty = 'لا يوجد سجل بعد.' }: { items: TimelineEntry[]; empty?: string }) {
  if (!items.length) return <p className="muted">{empty}</p>;
  return (
    <ol className="timeline" style={{ listStyle: 'none', padding: 0, margin: 0 }}>
      {items.map(i => (
        <li key={i.key} className="tl-item">
          <span className={`tl-dot ${i.tone ?? ''}`} aria-hidden />
          <div><div className="bold">{i.title}</div>
            {i.at && <div className="muted small">{new Intl.DateTimeFormat('ar', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(i.at))}</div>}
            {i.note && <div className="small pre" style={{ marginTop: 4 }}>{i.note}</div>}</div>
        </li>
      ))}
    </ol>
  );
}

/** Underlined tab strip; tabs are links so each section has its own URL. */
export function Tabs({ items, active }: { items: { href: string; label: string; key: string }[]; active: string }) {
  return (
    <nav className="tabs" aria-label="أقسام">
      {items.map(t => <Link key={t.key} href={t.href} aria-current={t.key === active ? 'page' : undefined}>{t.label}</Link>)}
    </nav>
  );
}
