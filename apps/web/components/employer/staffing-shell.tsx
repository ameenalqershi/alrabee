import Link from 'next/link';
import {Brand} from '../primitives';
import type {ReactNode} from 'react';
import styles from './staffing.module.css';
export const staffingRoot='/employer/staffing-requests';
export function StaffingShell({node,title,active,children,standalone=false}:{node:string;title:string;active:'list'|'new'|'messages'|'organization'|'notifications';children:ReactNode;standalone?:boolean}){
 return <div className={styles.page} data-figma-node={node}>
 <header className={styles.header}><Link href="/" aria-label="الربيع — الرئيسية"><Brand/></Link><strong>طلبات أصحاب العمل / الربيع</strong><Link className={styles.account} href="/account/security">حسابي</Link></header>
 <div className={standalone?styles.standalone:styles.layout}>{!standalone&&<aside className={styles.sidebar}><h2>طلبات أصحاب العمل</h2><nav aria-label="طلبات أصحاب العمل"><Link href={staffingRoot} aria-current={active==='list'?'location':undefined}>طلباتي</Link><Link href={staffingRoot+'/new'} aria-current={active==='new'?'page':undefined}>طلب احتياج جديد</Link><Link href="/employer/messages" aria-current={active==='messages'?'page':undefined}>التواصل مع الإدارة</Link><Link href="/employer/organizations" aria-current={active==='organization'?'page':undefined}>بيانات جهة العمل</Link><Link href="/employer/notifications" aria-current={active==='notifications'?'page':undefined}>الإشعارات</Link></nav><Link className={styles.sessionLink} href="/account/security">إدارة الجلسات</Link></aside>}
 <main className={styles.main}><h1>{title}</h1>{children}</main></div></div>;
}
