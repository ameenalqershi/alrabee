'use client';
import {useState,useRef,type FormEvent} from 'react';
import {useRouter} from 'next/navigation';
import {useQueryClient} from '@tanstack/react-query';
import Link from 'next/link';
import {PublicHeader} from '../public/header';
import {Brand,Button,Input} from '../primitives';
import {login,register,confirmEmail,validEmail,validPassword} from '../../lib/web-account';
import {httpStatus} from '../../lib/web-application';
import panel from '../qualification/application-preview.module.css';
import styles from './account.module.css';

function failure(e:unknown){return httpStatus(e)===401?'بيانات الدخول غير صحيحة أو الحساب غير مؤكد.':httpStatus(e)===429?'عدد المحاولات كبير. حاول لاحقاً.':httpStatus(e)===503?'الخدمة غير متاحة مؤقتاً.':httpStatus(e)===400?'تحقق من البيانات المدخلة.':'تعذر إتمام العملية، حاول مجدداً.';}
function value(form:FormData,key:string){return String(form.get(key)??'');}
export function Auth({mode}:{mode:'login'|'register'}){
 const isLogin=mode==='login',router=useRouter(),client=useQueryClient();
 const [pending,setPending]=useState(false),[error,setError]=useState(''),[ack,setAck]=useState(false);
 const lock=useRef(false);
 async function send(e:FormEvent<HTMLFormElement>){
  e.preventDefault();if(lock.current)return;
  const el=e.currentTarget,f=new FormData(el),email=value(f,'email').trim(),password=value(f,'password'),name=value(f,'name');
  if(!validEmail(email)||!validPassword(password)||(!isLogin&&(!name.trim()||name.length>160))){setError('تحقق من البريد والاسم وكلمة المرور (12 إلى 128 حرفاً).');return;}
  lock.current=true;setPending(true);setError('');
  try{
   if(isLogin){const session=await login(email,password);await client.cancelQueries();client.clear();el.reset();router.replace(session.accountKind==='Candidate'?'/candidate/profile':'/');router.refresh();}
   else{await register(name,email,password,value(f,'accountKind'),value(f,'phone').trim());el.reset();setAck(true);}
  }catch(e){setError(failure(e));const input=el.elements.namedItem('password');if(input instanceof HTMLInputElement)input.value='';}
  finally{lock.current=false;setPending(false);}
 }
 return <div className={panel.page} data-figma-node={isLogin?'1:289':'1:310'}><PublicHeader/><main className={panel.panel} data-figma-node={isLogin?'1:301':'1:322'}><h1>{isLogin?'أهلاً بعودتك':'ابدأ رحلتك المهنية'}</h1><p className={panel.subtitle}>{isLogin?'سجّل دخولك لتواصل رحلتك':'انضم إلى الربيع اليوم'}</p>
 {ack?<div role="status" className={styles.notice}>تم استلام الطلب. إذا كان البريد مؤهلاً فسيصلك رمز التأكيد. <Link href="/confirm-email">تأكيد الحساب</Link></div>:<form onSubmit={send}>
 <div className={styles.fields}>
 {!isLogin&&<Input name="name" aria-label="الاسم الكامل" placeholder="الاسم الكامل" autoComplete="name" required maxLength={160}/>}
 <Input name="email" type="email" dir="ltr" aria-label="البريد الإلكتروني" placeholder="البريد الإلكتروني" autoComplete="email" required maxLength={254}/>
 {!isLogin&&<Input name="phone" type="tel" dir="ltr" aria-label="رقم الهاتف" placeholder="رقم الهاتف (اختياري)" autoComplete="tel" pattern="[+]?[0-9]{7,15}" maxLength={16} title="7 إلى 15 رقماً مع علامة + اختيارية"/>}
 <Input name="password" type="password" aria-label="كلمة المرور" placeholder="كلمة المرور" autoComplete={isLogin?'current-password':'new-password'} minLength={12} maxLength={128} required/>
 </div>{!isLogin&&<select name="accountKind" className={styles.registrationKind} aria-label="نوع الحساب" defaultValue="Candidate"><option value="Candidate">باحث عن عمل</option><option value="Employer">صاحب عمل</option></select>}<Button className={isLogin?styles.submit:styles.registerSubmit} variant="accent" type="submit" disabled={pending}>{pending?'جارٍ المعالجة…':isLogin?'تسجيل الدخول':'إنشاء حساب'}</Button>
 {error&&<p className={styles.notice} role="alert">{error}</p>}
 </form>}
 <div className={styles.links}>{isLogin?<><Link href="/register">إنشاء حساب</Link><Link href="/confirm-email">تأكيد الحساب</Link></>:<Link href="/login">تسجيل الدخول</Link>}</div>
 </main></div>;
}
export function ConfirmAccount(){
 const [pending,setPending]=useState(false),[done,setDone]=useState(false),[error,setError]=useState('');const lock=useRef(false);
 async function submit(e:FormEvent<HTMLFormElement>){e.preventDefault();if(lock.current)return;const el=e.currentTarget,f=new FormData(el),token=value(f,'token'),password=value(f,'password');
 if(!token.trim()||!validPassword(password)){setError('أدخل رمز التأكيد وكلمة مرور نهائية من 12 إلى 128 حرفاً.');return;}
 lock.current=true;setPending(true);setError('');try{await confirmEmail(token,password);el.reset();setDone(true);}catch(e){setError(failure(e));const input=el.elements.namedItem('password');if(input instanceof HTMLInputElement)input.value='';}finally{lock.current=false;setPending(false);}}
 return <div className={panel.page} data-figma-node="14:4983"><header className={styles.confirmHeader}><Link href="/" aria-label="الربيع"><Brand/></Link><span>الحساب والمساعدة / الربيع</span></header><main className={styles.confirmMain}><h1>تأكيد الحساب</h1><p>تحقق من بريدك الإلكتروني</p><div className={styles.confirmForm}>{done?<p role="status">تم تأكيد الحساب. <Link href="/login">تسجيل الدخول</Link></p>:<form onSubmit={submit}><h2>البيانات المطلوبة</h2><label htmlFor="confirmation-token">رمز التحقق المرسل إلى البريد</label><Input id="confirmation-token" name="token" placeholder="رمز التحقق المرسل إلى البريد" required maxLength={256} autoComplete="one-time-code"/><label htmlFor="final-password">كلمة المرور النهائية</label><Input id="final-password" name="password" type="password" placeholder="اختر كلمة مرور نهائية" autoComplete="new-password" required minLength={12} maxLength={128}/><Button variant="accent" type="submit" disabled={pending}>تأكيد الحساب</Button>{error&&<p role="alert" className={styles.notice}>{error}</p>}</form>}</div></main></div>;
}
