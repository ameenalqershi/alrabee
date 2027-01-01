import 'dart:math';
import 'dart:async';
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import '../catalog.dart';
import 'api.dart';
import 'figma_bindings.dart';
import 'display.dart';
import 'workflow.dart';
import 'account.dart';
import 'cv.dart';
import 'employer.dart';
import 'job_filters.dart';
import 'settings.dart';
import 'admin_console.dart';
import 'system_states.dart';
import 'directory.dart';
import 'readiness.dart';
import 'interview_queue.dart';
import 'workflow_history.dart';
import 'record_paging.dart';
import 'pickers.dart';

List<DesignScreen> visibleDesigns(List<DesignScreen> designs)=>designs.where((d)=>!const {'C14','C15','A25'}.contains(d.id)).toList(growable:false);


class LiveApp extends StatefulWidget {
 final AppRole role; final String title; final List<DesignScreen> designs; final MobileApi? api;
 const LiveApp({super.key,required this.role,required this.title,required this.designs,this.api});
 @override State<LiveApp> createState()=>_LiveAppState();
}
class _LiveAppState extends State<LiveApp> with WidgetsBindingObserver{
 MobileApi? api;
 final messengerKey=GlobalKey<ScaffoldMessengerState>();
 GlobalKey<NavigatorState> navigatorKey=GlobalKey<NavigatorState>();
 StreamSubscription<SessionChange>? sessionSubscription;
 int sessionGeneration=0;
 @override void initState(){super.initState();WidgetsBinding.instance.addObserver(this);api=widget.api;
  const origin=String.fromEnvironment('ALRABEE_API_ORIGIN');
  if(api==null&&!kIsWeb&&origin.isNotEmpty){try{api=MobileApi(Uri.parse(origin),widget.role);}catch(_){}}
  sessionSubscription=api?.sessionChanges.listen(onSessionChange);
 }
 void onSessionChange(SessionChange change){
 if(!mounted)return;
 if(change==SessionChange.signedOut){
 // Discard the entire private route stack, not just the visible page.
 setState((){
 sessionGeneration++;
 navigatorKey=GlobalKey<NavigatorState>();
 });
 if(api?.sessionEnded==true)messengerKey.currentState?.showSnackBar(const SnackBar(content:Text('انتهت جلستك. سجّل الدخول من جديد.')));
 }else{setState((){});}
 }
 @override void didChangeAppLifecycleState(AppLifecycleState state){
  if(state==AppLifecycleState.resumed)api?.checkSessionExpiry();
 }
 @override void dispose(){WidgetsBinding.instance.removeObserver(this);unawaited(sessionSubscription?.cancel());if(widget.api==null)api?.close();super.dispose();}
 @override Widget build(BuildContext context)=>MaterialApp(navigatorKey:navigatorKey,scaffoldMessengerKey:messengerKey,debugShowCheckedModeBanner:false,
 locale:const Locale('ar'),supportedLocales:const [Locale('ar')],localizationsDelegates:GlobalMaterialLocalizations.delegates,
 theme:ThemeData(fontFamily:'packages/alrabee_design/Tajawal',colorScheme:ColorScheme.fromSeed(seedColor:const Color(0xffea580c)),scaffoldBackgroundColor:const Color(0xfffaf8f4),appBarTheme:const AppBarTheme(backgroundColor:Colors.white,foregroundColor:Color(0xff202124)),
 // Keeps confirmations clear of the navigation at the bottom of every frame.
 snackBarTheme:const SnackBarThemeData(behavior:SnackBarBehavior.floating,insetPadding:EdgeInsets.fromLTRB(16,5,16,96))),
 builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!),
 home:Builder(builder:(context)=>Scaffold(appBar:AppBar(title:Text(widget.title),actions:[if(kDebugMode)IconButton(tooltip:'معاينة Figma',icon:const Icon(Icons.design_services),onPressed:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>Scaffold(appBar:AppBar(title:const Text('معاينة التصميم فقط')),body:ListView(children:[for(final d in visibleDesigns(widget.designs))ListTile(title:Text(d.title),onTap:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>DesignPreview(screen:d))))])))))]),
 body:api==null?const Center(child:Padding(padding:EdgeInsets.all(24),child:Text('لم يُضبط عنوان HTTPS لخادم الاختبار. معاينات Figma متاحة من شريط العنوان.'))):RoleHome(key:ValueKey(sessionGeneration),api:api!))));
}
class RoleHome extends StatefulWidget{
 final MobileApi api; const RoleHome({super.key,required this.api});
 @override State<RoleHome> createState()=>_RoleHomeState();
}
enum MobileSection { browse, applications, saved, staffing, administration, account }
List<MobileSection> roleSections(MobileApi api){
 if(!api.signedIn)return api.role==AppRole.candidate?[MobileSection.browse,MobileSection.account]:[MobileSection.account];
 return switch(api.role){
 AppRole.candidate=>[MobileSection.browse,MobileSection.applications,MobileSection.saved,MobileSection.account],
 AppRole.employer=>[MobileSection.staffing,MobileSection.account],
 AppRole.admin=>[MobileSection.administration,MobileSection.account],
 };
}
class _RoleHomeState extends State<RoleHome>{
 MobileApi get api=>widget.api;
 MobileSection? selected;
 bool busy=false;
 Future<void> login()async{await Navigator.push<bool>(context,MaterialPageRoute(builder:(_)=>LoginPage(api:api)));if(mounted)setState(()=>selected=null);}
 Future<void> logout()async{
 final messenger=ScaffoldMessenger.of(context);
 final client=api;
 setState(()=>busy=true);
 try{await client.logout();}
 // The private home is disposed immediately, but its root messenger survives.
 catch(_){if(messenger.mounted&&!client.signedIn)messenger.showSnackBar(const SnackBar(content:Text('تم تسجيل الخروج من الجهاز، وتعذر تأكيد إنهاء الجلسة على الخادم.')));}
 finally{if(mounted)setState((){busy=false;selected=null;});}
 }
 Future<void> open(Widget page)async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>page));if(mounted)setState((){});}
 Widget nav(String title,IconData icon,Widget page)=>Card(child:ListTile(leading:Icon(icon),title:Text(title),trailing:const Icon(Icons.chevron_right),onTap:busy?null:()=>open(page)));
 (String,IconData) destination(MobileSection section)=>switch(section){
 MobileSection.browse=>('الوظائف',Icons.search),
 MobileSection.applications=>('الطلبات',Icons.assignment),
 MobileSection.saved=>('المحفوظة',Icons.bookmark),
 MobileSection.staffing=>('الاحتياجات',Icons.assignment),
 MobileSection.administration=>('الإدارة',Icons.dashboard),
 MobileSection.account=>('حسابي',Icons.person),
 };
 @override Widget build(BuildContext context){
 final sections=roleSections(api),active=sections.contains(selected)?selected!:sections.first;
 return Column(children:[
 Expanded(child:ListView(key:ValueKey(active),padding:const EdgeInsets.all(16),children:[
 if(active==MobileSection.account)...[
 nav('مركز المساعدة',Icons.help_outline,ReadinessPage(api:api,kind:'help')),
 nav('معلومات الخصوصية',Icons.info_outline,ReadinessPage(api:api,kind:'privacyInfo')),
 if(!api.signedIn)FilledButton(onPressed:busy?null:login,child:const Text('تسجيل الدخول'))else OutlinedButton(onPressed:busy?null:logout,child:const Text('تسجيل الخروج')),
 if(!api.signedIn&&api.role!=AppRole.admin)...[
 nav('إنشاء حساب',Icons.person_add,AccountPage(api:api,mode:AccountMode.register)),
 nav('تأكيد الحساب',Icons.mark_email_read,AccountPage(api:api,mode:AccountMode.confirm)),
 nav('استعادة كلمة المرور',Icons.lock_reset,AccountPage(api:api,mode:AccountMode.recover)),
 ],
 if(api.signedIn)...[
 nav('الأمان والجلسات',Icons.security,SessionsPage(api:api)),
 if(api.role!=AppRole.admin)...[
 nav('الخصوصية وبياناتي',Icons.privacy_tip,PrivacyPage(api:api)),
 nav('تفضيلات الإشعارات',Icons.notifications_active,NotificationPreferencesPage(api:api)),
 nav('الإشعارات',Icons.notifications,NotificationPage(api:api)),
 ],
 if(api.role==AppRole.candidate)...[
 nav('الملف الشخصي',Icons.person,ProfilePage(api:api)),
 nav('السير الذاتية',Icons.description,CvPage(api:api)),
 ],
 ],
 ],
 if(active==MobileSection.browse)...[
 nav('الرئيسية',Icons.home,JobsPage(api:api,isHome:true)),
 nav('استكشاف الوظائف',Icons.search,JobsPage(api:api)),
 nav('دليل الشركات',Icons.business,CompaniesPage(api:api,openJob:(c,id)=>Navigator.push(c,MaterialPageRoute(builder:(_)=>JobPage(api:api,id:id))))),
 ],
 if(active==MobileSection.applications&&api.signedIn)
 nav('طلباتي',Icons.assignment,RecordsPage(api:api,title:'طلباتي',operation:'ListCandidateApplications',kind:'applications')),
 if(active==MobileSection.saved&&api.signedIn)
 nav('الوظائف المحفوظة',Icons.bookmark,RecordsPage(api:api,title:'المحفوظة',operation:'ListSavedJobs',kind:'saved')),
 if(active==MobileSection.staffing&&api.signedIn)...[
 nav('مؤشرات الاحتياجات',Icons.bar_chart,EmployerDashboardPage(api:api)),
 nav('طلباتي',Icons.assignment,RecordsPage(api:api,title:'طلبات الاحتياج',operation:'ListEmployerStaffing',kind:'staffing')),
 nav('طلب احتياج جديد',Icons.add,StaffingForm(api:api)),
 nav('جهات العمل',Icons.business,OrganizationsPage(api:api)),
 ],
 if(active==MobileSection.administration&&api.signedIn)...[
 if(canReadQueue(api))nav('طابور المقابلات',Icons.event,InterviewQueuePage(api:api)),
 nav('صلاحيات جلستي',Icons.security,ReadinessPage(api:api,kind:'permissions')),
 nav('معلومات الخدمة',Icons.info_outline,ReadinessPage(api:api,kind:'platform')),
 if(api.hasPermission('ManageUsers'))nav('إدارة المستخدمين',Icons.manage_accounts,UsersPage(api:api)),
 if(api.hasPermission('ManageStaff'))nav('المشرفون والصلاحيات',Icons.admin_panel_settings,StaffMembersPage(api:api)),
 for(final item in [('dashboard','لوحة الإدارة',Icons.dashboard),('organizations','إدارة جهات العمل',Icons.business),('verification','طابور التحقق',Icons.verified),('reports','البلاغات',Icons.flag),('audit','سجل التدقيق',Icons.history),('statistics','الإحصاءات',Icons.bar_chart),('operations','مؤشرات التشغيل',Icons.monitor_heart),('privacyQueue','طلبات الخصوصية',Icons.privacy_tip),('cancellations','طلبات إلغاء الاحتياج',Icons.cancel)])
 if(consoleAllowed(api,item.$1))nav(item.$2,item.$3,AdminConsolePage(api:api,kind:item.$1)),
 if(api.hasPermission('ReviewStaffing'))...[
 nav('الرسائل الواردة',Icons.mail,StaffInboxPage(api:api)),
 nav('طلبات الاحتياج الوظيفي',Icons.assignment,RecordsPage(api:api,title:'طلبات الاحتياج',operation:'ListStaffStaffing',kind:'staffing')),
 ],
 if(['PrepareJob','PublishJob','EditJob','CloseJob'].any(api.hasPermission))nav('الإعلانات',Icons.work,RecordsPage(api:api,title:'الإعلانات',operation:'ListStaffJobs',kind:'staffjobs')),
 ],
 ])),
 if(sections.length>1)NavigationBar(selectedIndex:sections.indexOf(active),onDestinationSelected:busy?null:(i)=>setState(()=>selected=sections[i]),destinations:[for(final section in sections)NavigationDestination(icon:Icon(destination(section).$2),label:destination(section).$1)]),
 ]);
 }
}
class LoginPage extends StatefulWidget{
 final MobileApi api;const LoginPage({super.key,required this.api});
 @override State<LoginPage> createState()=>_LoginPageState();
}
class _LoginPageState extends State<LoginPage>{
 final email=TextEditingController(),password=TextEditingController(),code=TextEditingController();
 bool busy=false;String? error;
 @override void dispose(){email.dispose();password.dispose();code.dispose();super.dispose();}
 Future<void> submit()async{
 if(busy)return;
 if(email.text.trim().isEmpty||password.text.isEmpty||widget.api.role==AppRole.admin&&!RegExp(r'^[0-9]{6}$').hasMatch(code.text)){setState(()=>error='تحقق من بيانات الدخول');return;}
 setState((){busy=true;error=null;});
 try{await widget.api.login(email.text.trim(),password.text,code:widget.api.role==AppRole.admin?code.text:null);if(mounted)Navigator.pop(context,true);}
 catch(e){if(mounted)setState(()=>error=e is ApiFailure&&e.status==401?'بيانات الدخول غير صحيحة، أو أن الحساب غير مؤكد أو موقوف.':msg(e));}
 finally{if(mounted){password.clear();code.clear();setState(()=>busy=false);}}
 }
 @override Widget build(BuildContext context)=>PopScope(canPop:!busy,child:Scaffold(body:FigmaViewport(child:loginFrame(
 isStaff:widget.api.role==AppRole.admin,
 email:input(email,widget.api.role==AppRole.admin?'البريد المهني':'البريد الإلكتروني',key:const Key('email'),enabled:!busy,keyboard:TextInputType.emailAddress),
 password:input(password,'كلمة المرور',key:const Key('password'),secret:true,enabled:!busy),
 code:input(code,'رمز التحقق من 6 أرقام',key:const Key('mfa'),secret:true,enabled:!busy,keyboard:TextInputType.number),
 submit:action(busy?'جارٍ التحقق':'تسجيل الدخول',busy?null:submit),
 error:error==null?const SizedBox.shrink():Text(error!,style:const TextStyle(color:Colors.red)),back:(){if(!busy)Navigator.pop(context);},
 ))));
}
class JobsPage extends StatefulWidget{
 final MobileApi api;final bool isHome;const JobsPage({super.key,required this.api,this.isHome=false});
 @override State<JobsPage> createState()=>_JobsPageState();
}
class _JobsPageState extends State<JobsPage>{
 final search=TextEditingController();JobFilters draft=JobFilters(),applied=JobFilters();
 List<Json> items=[];Json? cursor;bool busy=false;String? error;Object? failure;String term='';
 @override void initState(){super.initState();load();}
 @override void dispose(){search.dispose();super.dispose();}
 Future<void> load({bool more=false})async{
 if(busy)return;
 if(!more&&(search.text.trim().length==1||search.text.trim().length>100)){setState(()=>error='أدخل من حرفين إلى 100 حرف للبحث');return;}
 if(more&&cursor==null)return;
 setState((){busy=true;error=null;failure=null;if(!more){items=[];cursor=null;term=search.text.trim();applied=draft;}});
 try{final data=await widget.api.jobs(term:term,modes:applied.modes,cities:applied.cities,categories:applied.categories,employment:applied.employment,experienceYears:applied.experienceYears,publishedSince:applied.publishedSince,cursor:more?cursor:null);if(mounted)setState((){final seen=items.map((x)=>x['id']).toSet();items.addAll(records(data).where((x)=>seen.add(x['id'])));cursor=data['next'] as Json?;});}
 catch(e){if(mounted)setState((){error=msg(e);failure=e;});}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:jobsFrame(
 isHome:widget.isHome,
 search:widget.isHome?Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[const Text('اعثر على الوظيفة المناسبة'),input(search,'المسمى الوظيفي أو المهارة',key:const Key('search'),onSubmit:(_)=>load())]):input(search,'المسمى الوظيفي أو المهارة',key:const Key('search'),onSubmit:(_)=>load()),
 filters:Row(children:[Expanded(child:OutlinedButton.icon(onPressed:busy?null:()async{
 final next=await showDialog<JobFilters>(context:context,builder:(_)=>JobFiltersDialog(initial:draft));
 if(mounted&&next!=null){setState(()=>draft=next);await load();}
 },icon:const Icon(Icons.tune),label:Text('تصفية (${draft.count})'))),const SizedBox(width:8),Expanded(child:action('بحث',busy?null:()=>load()))]),
 results:ListView(padding:EdgeInsets.zero,children:[
 if(busy)const Center(child:CircularProgressIndicator()),
 if(error!=null)...[Text(error!),if(failure==null||!const [SystemState.expired,SystemState.forbidden].contains(errorState(failure!)))TextButton(onPressed:busy?null:()=>load(),child:const Text('إعادة المحاولة'))],
 if(!busy&&error==null&&items.isEmpty)ListFeedback(busy:false,empty:true,reset:()=>load()),
 for(final job in items)Padding(padding:const EdgeInsets.only(bottom:12),child:FigmaJobCard(title:textValue(job['title']),subtitle:confidential,metadata:[if((job['city']??'')!='')textValue(job['city']),label(job['employmentType']),label(job['workMode'])].join(' • '),onTap:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>JobPage(api:widget.api,id:job['id']))))),
 if(cursor!=null)OutlinedButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 ]),
 back:()=>Navigator.pop(context),
 )));
}
/// Facts of one public advertisement, in reading order; missing ones are left out.
List<String> jobFacts(Json job)=>[
 if((job['city']??'')!='')'المدينة: ${textValue(job['city'])}',
 if(job['workMode']!=null)'طريقة العمل: ${label(job['workMode'])}',
 if(job['category']!=null)'المجال: ${textValue(job['category'])}',
 'الخبرة: ${switch(job['minimumExperienceYears']){null=>'غير محددة',0=>'بدون خبرة',1=>'سنة واحدة على الأقل',2=>'سنتان على الأقل',final int n when n>10=>'$n سنة على الأقل',final n=>'$n سنوات على الأقل'}}',
 if(job['publishedAt']!=null)'نُشرت في ${dateText(job['publishedAt'],time:false)}',
 if(job['expiresAt']!=null)'التقديم حتى ${dateText(job['expiresAt'])}',
];
class JobPage extends StatefulWidget{
 final MobileApi api;final String id;const JobPage({super.key,required this.api,required this.id});
 @override State<JobPage> createState()=>_JobPageState();
}
class _JobPageState extends State<JobPage>{
 Json? data;bool busy=true,writing=false,saved=false;String? error,applied;Object? failure;
 bool get candidate=>widget.api.signedIn&&widget.api.role==AppRole.candidate;
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 setState((){busy=true;error=null;failure=null;data=null;});
 try{final x=await widget.api.call('ReadPublicJob',path:{'id':widget.id});if(mounted)setState(()=>data=x as Json);if(candidate)await own();}
 catch(e){if(mounted)setState((){error=msg(e);failure=e;});}finally{if(mounted)setState(()=>busy=false);}
 }
 /// Shows what the candidate already did with this job. Only the latest records are
 /// read; the server stays the authority, and failing to read them hides nothing.
 Future<void> own()async{
 try{
 final a=records(await widget.api.call('ListCandidateApplications',query:{'limit':'50'})).where((r)=>r['jobId']==widget.id).firstOrNull;
 final s=records(await widget.api.call('ListSavedJobs',query:{'limit':'50'})).any((r)=>r['jobId']==widget.id);
 if(mounted)setState((){applied=a?['status'] as String?;saved=s;});
 }catch(_){}
 }
 Future<bool> signIn()async{
 if(!widget.api.signedIn)await Navigator.push(context,MaterialPageRoute(builder:(_)=>LoginPage(api:widget.api)));
 if(mounted&&candidate)await own();
 return mounted&&candidate;
 }
 Future<void> apply()async{
 if(!await signIn()||!mounted||applied!=null)return;
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>ApplyPage(api:widget.api,jobId:widget.id)));
 if(mounted)await own();
 }
 Future<void> save()async{
 final guest=!widget.api.signedIn;
 if(!await signIn()||!mounted||guest&&saved)return;
 final remove=saved;
 setState(()=>writing=true);
 try{await widget.api.call(remove?'RemoveSavedJob':'SaveJob',path:{'id':widget.id});if(mounted){setState(()=>saved=!remove);ScaffoldMessenger.of(context).showSnackBar(SnackBar(content:Text(remove?'أُزيلت الوظيفة من المحفوظة.':'حُفظت الوظيفة في قائمتك.')));}}
 catch(e){if(mounted)ScaffoldMessenger.of(context).showSnackBar(SnackBar(content:Text(msg(e))));}
 finally{if(mounted)setState(()=>writing=false);}
 }
 @override Widget build(BuildContext context){
 if(busy)return const SystemStatePage(state:SystemState.loading);
 if(failure!=null)return SystemStatePage(state:errorState(failure!),detail:error,retry:load,signIn:()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>LoginPage(api:widget.api)));if(mounted)await load();});
 return Scaffold(body:FigmaViewport(child:detailFrame(
 title:busy?'جارٍ التحميل':error!=null?'الوظيفة غير متاحة':textValue(data!['title']),
 subtitle:confidential,type:data==null?'':label(data!['employmentType']),
 description:Card(child:Padding(padding:const EdgeInsets.all(12),child:busy?const Center(child:CircularProgressIndicator()):error!=null?Column(children:[Text(error!),TextButton(onPressed:load,child:const Text('إعادة المحاولة'))]):ListView(padding:EdgeInsets.zero,children:[if(applied!=null)Text('قدّمت على هذه الوظيفة · الحالة: ${label(applied)}',style:const TextStyle(fontWeight:FontWeight.w700)),for(final f in jobFacts(data!))Text(f),const Divider(),Text(textValue(data!['description'])),if(widget.api.signedIn&&widget.api.role==AppRole.candidate)TextButton(onPressed:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>JobReportPage(api:widget.api,jobId:widget.id))),child:const Text('الإبلاغ عن وظيفة'))]))),
 applyButton:action(applied!=null?'تم التقديم':widget.api.signedIn?'قدّم الآن':'سجّل الدخول للتقديم',data!=null&&applied==null?apply:null),
 saveButton:action(saved?'إزالة من المحفوظة':widget.api.signedIn?'حفظ الوظيفة':'سجّل الدخول للحفظ',data!=null&&!writing?save:null,secondary:true),
 back:()=>Navigator.pop(context),
 )));
 }
}
class ApplyPage extends StatefulWidget{
 final MobileApi api;final String jobId;const ApplyPage({super.key,required this.api,required this.jobId});
 @override State<ApplyPage> createState()=>_ApplyPageState();
}
class _ApplyPageState extends State<ApplyPage>{
 List<Json> cvs=[];String? selected,error;bool consent=false,busy=true,submitting=false;Json? receipt;
 final letter=TextEditingController();
 @override void initState(){super.initState();load();}
 @override void dispose(){letter.dispose();super.dispose();}
 Future<void> load()async{
 setState((){busy=true;error=null;});
 try{final x=records(await widget.api.call('ListCandidateCvs'));if(mounted)setState(()=>cvs=x.where((c)=>c['status']=='Clean').toList());}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> submit()async{
 if(!consent||selected==null||submitting)return;
 setState((){submitting=true;error=null;});
 try{final r=await widget.api.call('SubmitApplication',path:{'id':widget.jobId},body:{'documentId':selected,'consentVersion':'cv-sharing-v1','coverLetter':letter.text.trim().isEmpty?null:letter.text.trim()});if(mounted)setState(()=>receipt=r as Json);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>submitting=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:receipt!=null?receiptFrame(textValue(receipt!['id']),()=>Navigator.pop(context)):applicationFrame(back:()=>Navigator.pop(context),form:ListView(padding:EdgeInsets.zero,children:[
 if(busy)const CircularProgressIndicator(),if(!busy&&cvs.isEmpty)const Text('لا توجد سيرة ذاتية مفحوصة وجاهزة.'),
 TextButton(onPressed:busy||submitting?null:()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>CvPage(api:widget.api)));if(mounted){setState(()=>selected=null);await load();}},child:const Text('رفع وإدارة السير الذاتية')),
 for(final c in cvs)ListTile(title:Text(textValue(c['name'])),trailing:Icon(selected==c['id']?Icons.radio_button_checked:Icons.radio_button_off),onTap:submitting?null:()=>setState(()=>selected=c['id'] as String)),
 TextField(controller:letter,maxLength:8000,maxLines:3,enabled:!submitting,decoration:const InputDecoration(labelText:'رسالة التقديم (اختياري)')),
 CheckboxListTile(value:consent,onChanged:submitting?null:(v)=>setState(()=>consent=v??false),title:const Text('أوافق على مشاركة السيرة مع إدارة الربيع لمعالجة طلبي')),
 FilledButton(onPressed:!busy&&!submitting&&consent&&selected!=null?submit:null,child:const Text('إرسال الطلب')),
 if(error!=null)Text(error!),
 ]))));
}
class ObjectPage extends StatefulWidget{
 final MobileApi api;final String title,operation;final Map<String,String> fields,path;
 const ObjectPage({super.key,required this.api,required this.title,required this.operation,required this.fields,this.path=const{}});
 @override State<ObjectPage> createState()=>_ObjectPageState();
}
class _ObjectPageState extends State<ObjectPage>{
 late Future<dynamic> future;
 @override void initState(){super.initState();future=widget.api.call(widget.operation,path:widget.path);}
 @override Widget build(BuildContext context)=>Scaffold(appBar:AppBar(title:Text(widget.title)),body:FutureBuilder(future:future,builder:(context,s){
 if(s.connectionState!=ConnectionState.done)return const SystemStatePage(state:SystemState.loading);
 if(s.hasError)return SystemStatePage(state:errorState(s.error!),detail:msg(s.error!),retry:()=>setState(()=>future=widget.api.call(widget.operation,path:widget.path)),signIn:()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>LoginPage(api:widget.api)));if(mounted)setState(()=>future=widget.api.call(widget.operation,path:widget.path));});
 final data=s.data as Json;return ListView(padding:const EdgeInsets.all(16),children:[for(final f in widget.fields.entries)ListTile(title:Text(f.value),subtitle:Text(label(data[f.key])))]);
 }));
}
class RecordsPage extends StatefulWidget{
 final MobileApi api;final String title,operation,kind;
 const RecordsPage({super.key,required this.api,required this.title,required this.operation,required this.kind});
 @override State<RecordsPage> createState()=>_RecordsPageState();
}
class _RecordsPageState extends State<RecordsPage>{
 List<Json> items=[];Map<String,dynamic>? next;bool busy=false;String? error,status;bool failedMore=false;
 @override void initState(){super.initState();load();}
 Future<void> load({bool more=false})async{
 if(busy||more&&next==null)return;
 final cursor=more?next:null;
 setState((){busy=true;error=null;failedMore=false;if(!more){items=[];next=null;}});
 try{
 final x=await widget.api.call(widget.operation,query:recordQuery(widget.kind,status,cursor));
 final n=recordNext(widget.kind,x);
 if(cursor!=null&&n!=null&&mapEquals(cursor,n))throw const FormatException('Repeated cursor');
 final updated=mergeRecordPages(widget.kind,items,records(x));
 if(mounted)setState((){items=updated;next=n;});
 }catch(e){if(mounted)setState((){error=msg(e);failedMore=more;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> remove(String id)async{
 if(busy)return;setState(()=>busy=true);
 try{await widget.api.call('RemoveSavedJob',path:{'id':id});if(mounted)setState(()=>items.removeWhere((r)=>r['jobId']==id));}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> open(Json row)async{
 final k=widget.kind;Widget? page;
 if(k=='saved'&&row['job']!=null){page=JobPage(api:widget.api,id:row['jobId']);}
 if(k=='staffing'){page=WorkflowDetail(api:widget.api,id:row['id'],kind:WorkflowKind.staffing);}
 if(k=='applications'){page=WorkflowDetail(api:widget.api,id:row['id'],kind:WorkflowKind.application);}
 if(k=='staffjobs'){page=WorkflowDetail(api:widget.api,id:row['id'],kind:WorkflowKind.job);}
 if(page!=null){await Navigator.push(context,MaterialPageRoute(builder:(_)=>page!));if(mounted)await load();}
 }
 @override Widget build(BuildContext context){
 final content=ListView(padding:const EdgeInsets.all(4),children:[
 if(widget.kind=='applications')DropdownButtonFormField<String>(initialValue:status??'',decoration:const InputDecoration(labelText:'حالة الطلب'),items:[const DropdownMenuItem(value:'',child:Text('جميع الحالات')),for(final value in candidateApplicationStatuses)DropdownMenuItem(value:value,child:Text(label(value)))],onChanged:busy?null:(v){setState(()=>status=v==''?null:v);load();}),
 if(busy)const Center(child:CircularProgressIndicator()),if(error!=null)...[Text(error!),TextButton(onPressed:busy?null:()=>load(more:failedMore),child:const Text('إعادة المحاولة'))],if(!busy&&error==null&&items.isEmpty)const Text('لا توجد نتائج'),
 for(final r in items)Card(child:ListTile(title:Text(textValue(widget.kind=='saved'?((r['job'] as Json?)?['title']??'وظيفة غير متاحة'):(r['title']??r['jobTitle']??r['name']??(widget.kind=='applications'?'إعلان لم يعد منشوراً':'طلب')))),subtitle:Text([widget.kind=='staffing'?r['organizationName']:null,label(r['status']??r['availability']),if(r['createdAt']!=null)dateText(r['createdAt'])].whereType<String>().join(' · ')),onTap:busy?null:()=>open(r),trailing:widget.kind=='saved'?IconButton(onPressed:busy?null:()=>remove(r['jobId']),icon:const Icon(Icons.delete_outline)):null)),
 if(next!=null)OutlinedButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy?null:()=>load(),child:const Text('تحديث')),
]);
 if(['saved','applications','staffing','staffjobs'].contains(widget.kind)){
  final k=widget.kind=='staffing'?(widget.api.role==AppRole.admin?'admin':'employer'):widget.kind;
  return Scaffold(body:FigmaViewport(child:recordsFrame(k,content,()=>Navigator.pop(context),create:k=='employer'&&!busy?()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffingForm(api:widget.api)));if(mounted)await load();}:null)));
 }
 return Scaffold(appBar:AppBar(title:Text(widget.title)),body:content);
 }
}
class StaffingForm extends StatefulWidget{
 final MobileApi api;const StaffingForm({super.key,required this.api});
 @override State<StaffingForm> createState()=>_StaffingFormState();
}
class _StaffingFormState extends State<StaffingForm>{
 final title=TextEditingController(),count=TextEditingController(text:'1'),city=TextEditingController(),req=TextEditingController();
 List<Json> orgs=[];String? org,error;String type='FullTime',mode='OnSite';bool busy=true,submitting=false;Json? receipt,pending;String? key;
 @override void initState(){super.initState();load();}
 @override void dispose(){title.dispose();count.dispose();city.dispose();req.dispose();super.dispose();}
 Future<void> load()async{try{final list=records(await widget.api.call('ListEmployerOrganizations'));if(mounted)setState((){orgs=list.where((x)=>const ['Pending','Verified'].contains(x['status'])).toList();if(orgs.length==1)org=orgs.single['id'] as String;});}catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}}
 Future<void> send()async{
 if(submitting)return;final n=int.tryParse(count.text);
 if(pending==null){final missing=org==null?'اختر جهة العمل.':title.text.trim().isEmpty?'اكتب المسمى الوظيفي.':n==null||n<1||n>1000?'العدد بين 1 و1000.':city.text.trim().isEmpty&&mode!='Remote'?'اكتب المدينة، أو اختر العمل عن بعد.':req.text.trim().isEmpty?'اكتب المتطلبات.':null;if(missing!=null){setState(()=>error=missing);return;}
 pending={'organizationId':org,'details':{'title':title.text.trim(),'headcount':n,'city':city.text.trim(),'employmentType':type,'requirements':req.text.trim(),'workMode':mode}};
 final r=Random.secure();key=List.generate(24,(_)=>r.nextInt(256).toRadixString(16).padLeft(2,'0')).join();}
 setState((){submitting=true;error=null;});
 try{final data=await widget.api.call('SubmitStaffing',body:pending,headers:{'Idempotency-Key':key!});if(mounted)setState(()=>receipt=data as Json);}
 catch(e){if(mounted)setState((){error=msg(e);if(e is ApiFailure&&e.status==400){pending=null;key=null;}});}
 finally{if(mounted)setState(()=>submitting=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:receipt!=null?operationFrame('staffingReceipt',const SizedBox.shrink(),()=>Navigator.pop(context,true),subtitle:'رقم الطلب: '+textValue(receipt!['id'])):operationFrame('staffingForm',ListView(padding:EdgeInsets.zero,children:[
 if(busy)const CircularProgressIndicator(),if(!busy&&orgs.isEmpty&&error==null)...[const Text('سجّل جهة عملك أولًا، ثم أرسل الاحتياج باسمها.'),action('إضافة جهة عمل',()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>OrganizationsPage(api:widget.api)));if(mounted)await load();})],
 DropdownButton<String>(value:org,hint:const Text('جهة العمل'),items:[for(final o in orgs)DropdownMenuItem(value:o['id'] as String,child:Text(textValue(o['name'])))],onChanged:pending!=null?null:(v)=>setState(()=>org=v)),
 for(final entry in [(title,'المسمى',200),(count,'العدد',4),(city,'المدينة',120),(req,'المتطلبات',16000)])TextField(controller:entry.$1,maxLength:entry.$3,maxLines:entry.$1==req?4:1,keyboardType:entry.$1==count?TextInputType.number:null,enabled:pending==null,decoration:InputDecoration(labelText:entry.$2,suffixIcon:entry.$1==city?suggestionButton(city,knownCities,enabled:pending==null):null)),
 DropdownButton<String>(value:type,items:[for(final t in ['FullTime','PartTime','Contract','Internship','Temporary'])DropdownMenuItem(value:t,child:Text(label(t)))],onChanged:pending!=null?null:(v)=>setState(()=>type=v!)),
 DropdownButton<String>(value:mode,items:[for(final m in ['OnSite','Remote','Hybrid'])DropdownMenuItem(value:m,child:Text(label(m)))],onChanged:pending!=null?null:(v)=>setState(()=>mode=v!)),
 if(error!=null)Text(error!),FilledButton(onPressed:busy||submitting?null:send,child:Text(pending==null?'إرسال الاحتياج':'إعادة إرسال نفس الطلب')),
 ]),()=>Navigator.pop(context))));
}
