import { num } from '@/lib/format';

/** Simple accessible bar chart: values are also exposed as a visually hidden table. */
export function Bars({ data, label }: { data: [string, number][]; label: string }) {
  const max = Math.max(1, ...data.map(d => d[1]));
  const peak = Math.max(...data.map(d => d[1]));
  return (
    <figure style={{ margin: 0 }}>
      <div className="bars" aria-hidden>
        {data.map(([k, v]) => <div key={k} className={`bar ${v === peak && v > 0 ? 'peak' : ''}`} style={{ height: `${(v / max) * 100}%` }}><span>{num(v)}</span></div>)}
      </div>
      <div className="bar-labels" aria-hidden>{data.map(([k]) => <span key={k}>{k}</span>)}</div>
      <table className="sr-only"><caption>{label}</caption><tbody>{data.map(([k, v]) => <tr key={k}><th>{k}</th><td>{v}</td></tr>)}</tbody></table>
    </figure>
  );
}

/** Horizontal share bars for a status breakdown. */
export function Breakdown({ rows, total }: { rows: [string, number, string?][]; total: number }) {
  return (
    <div className="stack" style={{ gap: 10 }}>
      {rows.map(([k, v, tone]) => (
        <div key={k}>
          <div className="row" style={{ justifyContent: 'space-between' }}><span>{k}</span><span className="bold">{num(v)}<span className="muted small"> · {total ? Math.round((v / total) * 100) : 0}%</span></span></div>
          <div className="progress"><span style={{ width: `${total ? (v / total) * 100 : 0}%`, background: tone ? `var(--${tone})` : undefined }} /></div>
        </div>
      ))}
    </div>
  );
}
