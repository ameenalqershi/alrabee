import type { ButtonHTMLAttributes, InputHTMLAttributes } from 'react';
import styles from './primitives.module.css';
export function Button({variant='primary',className='',type='button',...props}:ButtonHTMLAttributes<HTMLButtonElement>&{variant?:'primary'|'accent'}) {
  return <button type={type} className={[styles.button,styles[variant],className].join(' ')} data-figma-component={variant==='primary'?'1:2':'1:4'} {...props}/>;
}
export function Input({className='',...props}:InputHTMLAttributes<HTMLInputElement>) {
  return <input className={[styles.input,className].join(' ')} data-figma-component="1:6" {...props}/>;
}
export type JobCardProps={title:string;company:string;meta:string;href:string;className?:string};
export function JobCard({title,company,meta,href,className=''}:JobCardProps) {
  return <article className={[styles.card,className].join(' ')} data-figma-component="1:8"><h3 className={styles.title}>{title}</h3><p className={styles.company}>{company}</p><p className={styles.meta}>{meta}</p><a className={styles.action} href={href}>عرض التفاصيل ←</a></article>;
}
export function Brand() {
  return <div className={styles.brand} data-figma-node="1:17"><img src="/assets/brand.svg" alt="" width={44} height={44}/><span className={styles.brandText}><span className={styles.brandArabic}>الربيع</span><span className={styles.brandEnglish} lang="en">ALRABEE</span></span></div>;
}

export type RecordProps = { title: string; detail: string; status: string; className?: string };
/** Figma 14:167 — reusable read-only record summary. */
export function RecordCard({title,detail,status,className=''}:RecordProps) {
  return <article className={[styles.recordCard,className].join(' ')} data-figma-component="14:167">
    <h3 data-figma-node="14:168">{title}</h3>
    <p data-figma-node="14:169">{detail}</p>
    <p data-figma-node="14:170">{status}</p>
  </article>;
}
/** Figma 14:171 — record list row; stacks for narrow viewports. */
export function RecordRow({title,detail,status,className=''}:RecordProps) {
  return <article className={[styles.recordRow,className].join(' ')} data-figma-component="14:171">
    <h3 data-figma-node="14:172">{title}</h3>
    <p data-figma-node="14:173">{detail}</p>
    <p data-figma-node="14:174">{status}</p>
  </article>;
}
