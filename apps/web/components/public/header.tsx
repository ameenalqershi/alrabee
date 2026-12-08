import Link from 'next/link';
import { Brand } from '../primitives';
import styles from './home.module.css';
export function PublicHeader(){
 return <header className={styles.header}><div className={styles.headerInner}>
 <Link href="/employer/staffing-requests/new" className={styles.employerButton+' '+styles.accentLink}>أرسل احتياجك الوظيفي</Link>
 <Link href="/login" className={styles.login}>تسجيل الدخول</Link>
 <nav className={styles.nav} aria-label="التنقل الرئيسي"><Link href="/">الرئيسية</Link><Link href="/jobs">الوظائف</Link><Link href="/companies">الشركات</Link><Link href="/about">من نحن</Link></nav>
 <Link href="/" aria-label="الربيع — الرئيسية" className={styles.brandLink}><Brand/></Link></div></header>;
}
