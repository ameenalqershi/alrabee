import Link from 'next/link';
import {Brand} from '../primitives';
import type {ReactNode} from 'react';
import styles from './staffing.module.css';
export const staffingRoot='/employer/staffing-requests';
export function StaffingShell({node,title,active,children}:{node:string;title:string;active:'list'|'new';children:ReactNode}){
 return <div className={styles.page} data-figma-node={node}>
 <header className={styles.header}><Link href="/" aria-label="الربيع — الرئيسية"><Brand/></Link><strong>طلبات أصحاب العمل / الربيع</strong><Link className={styles.account} href="/account/security">حسابي</Link></header>
 <div className={styles.layout}><aside className={styles.sidebar}><h2>طلبات أصحاب العمل</h2><nav aria-label="طلبات أصحاب العمل"><Link href={staffingRoot} aria-current={active==='list'?'location':undefined}>طلباتي</Link><Link href={staffingRoot+'/new'} aria-current={active==='new'?'page':undefined}>طلب احتياج جديد</Link>{['التواصل مع الإدارة','بيانات جهة العمل','الإشعارات'].map(label=><span key={label} aria-disabled="true" title="قيد التطوير">{label}</span>)}</nav><Link className={styles.sessionLink} href="/account/security">إدارة الجلسات</Link></aside>
 <main className={styles.main}><h1>{title}</h1>{children}</main></div></div>;
}
