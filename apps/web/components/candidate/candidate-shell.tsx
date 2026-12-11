import Link from 'next/link';
import type {ReactNode} from 'react';
import {Brand} from '../primitives';
import common from '../employer/staffing.module.css';
import styles from './candidate-actions.module.css';
export function CandidateShell({node,title,children,active='applications'}:{node:string;title:string;children:ReactNode;active?:'applications'|'jobs'|'profile'}){
 const nav=[['الرئيسية','/'],['الوظائف','/jobs'],['الشركات',null],['طلباتي','/candidate/applications'],['المحفوظة','/candidate/saved-jobs'],['ملفي المهني','/candidate/profile'],['الإشعارات',null],['الإعدادات','/account/security']];
 return <div className={common.page} data-figma-node={node}><header className={common.header+' '+styles.header}><Link href="/" aria-label="الربيع — الرئيسية"><Brand/></Link><strong>الباحث عن عمل / الربيع</strong><Link className={common.account} href="/account/security">حسابي</Link></header>
 <div className={common.layout}><aside className={common.sidebar+' '+styles.sidebar}><h2>الباحث عن عمل</h2><nav aria-label="الباحث عن عمل">{nav.map(([label,href])=>href?<Link key={label} href={href} aria-current={href===(active==='jobs'?'/jobs':active==='profile'?'/candidate/profile':'/candidate/applications')?'location':undefined}>{label}</Link>:<span key={label} aria-disabled="true">{label}</span>)}</nav><Link className={common.sessionLink} href="/account/security">إدارة الجلسات</Link></aside><main className={common.main}><h1>{title}</h1>{children}</main></div></div>;
}
