import type {Meta,StoryObj} from '@storybook/react-vite';
import {Brand,Button,Input} from '../primitives';
import home from './home-preview.module.css';
import styles from './application-preview.module.css';
// Static reference states only. No submission action, no simulated success route.
function Header(){return <header className={home.header}><div className={home.headerInner}><Button variant="accent" className={home.employerButton}>أرسل احتياجك الوظيفي</Button><span className={home.login}>تسجيل الدخول</span><nav className={home.nav} aria-label="التنقل الرئيسي"><span>الرئيسية</span><span>الوظائف</span><span>الشركات</span><span>من نحن</span></nav><Brand/></div></header>}
function ApplyPreview(){return <div className={styles.page} lang="ar" dir="rtl" data-figma-node="1:159"><Header/><main className={styles.panel} data-figma-node="1:171"><h1>قدّم على الوظيفة</h1><p className={styles.subtitle}>مطوّر برمجيات · جهة عمل سرية</p><div className={styles.fields}>{['الاسم الكامل','البريد الإلكتروني','رقم الهاتف','السيرة الذاتية PDF','رسالة تعريفية (اختياري)'].map(label=><Input key={label} aria-label={label} placeholder={label} readOnly/>)}</div><Button variant="accent" className={styles.submit} aria-disabled="true">إرسال الطلب</Button></main></div>}
function ConfirmationPreview(){return <div className={styles.page} lang="ar" dir="rtl" data-figma-node="1:186"><Header/><main className={styles.confirmation} data-figma-node="1:198"><div className={styles.success} aria-hidden="true">✓</div><h1>تم إرسال طلبك بنجاح</h1><p>يمكنك متابعة حالة طلبك من صفحة طلباتي.</p><div className={styles.actions}><Button variant="accent" aria-disabled="true">متابعة طلباتي</Button><Button aria-disabled="true">العودة إلى الوظائف</Button></div></main></div>}
const meta={title:'Qualification/WEB-04-05',parameters:{layout:'fullscreen'}} satisfies Meta;
export default meta;
export const Apply:StoryObj<typeof meta>={render:()=> <ApplyPreview/>};
export const Confirmation:StoryObj<typeof meta>={render:()=> <ConfirmationPreview/>};
