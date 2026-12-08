import { Brand, Button, Input, JobCard } from '../primitives';
import styles from './home-preview.module.css';

// Local Figma qualification fixture only. Not a production route or an API adapter.
const sampleJobs = [
 {title:'مصمم تجربة مستخدم',company:'استوديو نمو',meta:'عن بُعد · دوام جزئي',href:'/jobs/fixture-3'},
 {title:'محاسب مالي',company:'مجموعة مدار',meta:'عدن · دوام كامل',href:'/jobs/fixture-2'},
 {title:'مطوّر برمجيات',company:'شركة آفاق التقنية',meta:'صنعاء · دوام كامل',href:'/jobs/fixture-1'},
];
const categories=['تقنية','محاسبة','تسويق','تصميم','إدارة'];
export function HomePreview() {
 return <div className={styles.page} lang="ar" dir="rtl" data-figma-node="1:15">
  <header className={styles.header} data-figma-node="1:16">
   <div className={styles.headerInner}>
    <Button variant="accent" className={styles.employerButton}>أرسل احتياجك الوظيفي</Button>
    <a href="/login" className={styles.login}>تسجيل الدخول</a>
    <nav className={styles.nav} aria-label="التنقل الرئيسي">
     <a href="/">الرئيسية</a><a href="/jobs">الوظائف</a><a href="/companies">الشركات</a><a href="/about">من نحن</a>
    </nav>
    <Brand/>
   </div>
  </header>
  <main className={styles.main}>
   <section className={styles.hero} data-figma-node="1:27">
    <div className={styles.graphic} aria-hidden="true"><div className={styles.inset}><span className={styles.graphicNumber}>01</span><span className={styles.graphicLabel}>فرصتك القادمة</span></div></div>
    <div className={styles.heroContent}>
     <h1>طموحك بلا حدود.</h1>
     <p>اكتشف فرص العمل المناسبة لك، وابدأ رحلتك المهنية اليوم.</p>
     <form className={styles.search} action="/jobs" method="get">
      <Input name="q" aria-label="المسمى الوظيفي أو المهارة" placeholder="المسمى الوظيفي أو المهارة"/>
      <Input name="city" aria-label="المدينة أو العمل عن بُعد" placeholder="المدينة أو العمل عن بُعد"/>
      <Button variant="accent" type="submit">ابحث الآن</Button>
     </form>
    </div>
   </section>
   <section className={styles.latest} data-figma-node="1:40">
    <h2>أحدث الوظائف</h2><p>فرص مختارة تناسب طموحك</p>
    <div className={styles.jobs}>{sampleJobs.map(job=><JobCard key={job.href} {...job}/>)}</div>
   </section>
   <section className={styles.categories} data-figma-node="1:57">
    <h2>استكشف حسب التخصص</h2>
    <div className={styles.chips}>{categories.map(category=><a key={category} className={category==='تقنية'?styles.selected:''} href={'/jobs?category='+encodeURIComponent(category)}>{category}</a>)}</div>
   </section>
   <section className={styles.banner} data-figma-node="1:68">
    <div><h2>هل تبحث عن مواهب جديدة؟</h2><p>أرسل احتياجك الوظيفي إلى إدارة الربيع لتتولى النشر والتوظيف.</p></div>
    <Button>أرسل احتياجك الوظيفي</Button>
   </section>
  </main>
 </div>
}
