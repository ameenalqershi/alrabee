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
