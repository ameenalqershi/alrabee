import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'employer.dart';
import 'recruitment.dart';
import 'profile_sections.dart';
import 'cv.dart';
import 'workflow_history.dart';
import 'pickers.dart';

enum WorkflowKind { staffing, application, job }

/// Mirrors the documented state machine for UI affordances only.
/// Authorization and transition validity remain enforced by the server.
List<String> workflowCommands(WorkflowKind kind,AppRole role,String status){
 if(kind==WorkflowKind.application){
  return role==AppRole.candidate&&const ['Submitted','Review','Interview'].contains(status)?['Withdraw']:[];
 }
 if(kind==WorkflowKind.staffing){
  if(role==AppRole.employer)return [if(status=='NeedsInformation')'Clarify',if(const ['Submitted','UnderReview','NeedsInformation','Approved'].contains(status))'RequestCancellation'];
  if(role==AppRole.admin)return switch(status){
   'Submitted'=>['BeginReview'],'UnderReview'=>['RequestInformation','Approve','Reject'],'CancellationRequested'=>['Cancel','BeginReview'],_=>[],
  };
  return [];
 }
 if(role!=AppRole.admin)return [];
 return switch(status){
 'Draft'=>['SubmitForPublication','Close'],'Pending'=>['Publish','Reject','Close'],'Published'=>['Close'],_=>[],
 };
}
String workflowOperation(WorkflowKind kind,AppRole role){
 if(kind==WorkflowKind.application&&role==AppRole.candidate)return 'WithdrawCandidateApplication';
 if(kind==WorkflowKind.staffing&&role==AppRole.employer)return 'ChangeEmployerStaffing';
 if(kind==WorkflowKind.staffing&&role==AppRole.admin)return 'DecideStaffing';
 if(kind==WorkflowKind.job&&role==AppRole.admin)return 'DecideStaffJob';
 throw ArgumentError('Unsupported role');
}
String? commandPermission(WorkflowKind kind,String command){
 if(kind==WorkflowKind.staffing)return 'ReviewStaffing';
 if(kind==WorkflowKind.job)return switch(command){
 'SubmitForPublication'=>'PrepareJob','Publish'||'Reject'=>'PublishJob','Close'=>'CloseJob',_=>null};
 return null;
}
String commandLabel(String cmd)=>const {
 'Withdraw':'سحب الطلب','Clarify':'استكمال الاحتياج','RequestCancellation':'طلب إلغاء الاحتياج',
 'BeginReview':'بدء المراجعة','RequestInformation':'طلب معلومات إضافية','Approve':'اعتماد','Reject':'رفض',
 'Cancel':'اعتماد الإلغاء','SubmitForPublication':'إرسال للمراجعة والنشر','Publish':'نشر الإعلان','Close':'إغلاق الإعلان',
}[cmd]??cmd;
Json transitionPayload(WorkflowKind kind,Json snapshot,String command,String reason,{Json? details}){
 final revision=snapshot['revision'];
 if(revision is! int||revision<0)throw const FormatException('Invalid revision');
 if(kind==WorkflowKind.application)return {'revision':revision};
 final trimmed=reason.trim();
 if(trimmed.isEmpty||trimmed.length>(kind==WorkflowKind.job?1000:4000))throw const FormatException('Invalid reason');
 if(command=='Clarify'&&details==null)throw const FormatException('Details required');
 return {'revision':revision,'command':command,'reason':trimmed,if(command=='Clarify')'details':details};
}

/// Name of the company behind a request, when this account may read it. The request
/// stays usable without it, so a refusal or a failure is not reported.
Future<String?> organizationName(MobileApi api,dynamic id)async{
 if(id is! String||api.role==AppRole.admin&&!api.hasPermission('ReviewOrganizations'))return null;
 try{
 String? after;
 for(var page=0;page<20;page++){
 final rows=records(await api.call(api.role==AppRole.admin?'ListStaffOrganizations':'ListEmployerOrganizations',query:{if(after!=null)'after':after}));
 for(final r in rows)if(r['id']==id)return r['name'] as String?;
 if(api.role!=AppRole.admin||rows.length<50)return null;
 after=rows.last['id'] as String?;
 }
 }catch(_){}
 return null;
}
class WorkflowDetail extends StatefulWidget{
 final MobileApi api;final String id;final WorkflowKind kind;
 const WorkflowDetail({super.key,required this.api,required this.id,required this.kind});
 @override State<WorkflowDetail> createState()=>_WorkflowDetailState();
}
class _WorkflowDetailState extends State<WorkflowDetail>{
 Json? data;String? error,organization;bool busy=true;
 MobileApi get api=>widget.api;
 String get read=>switch(widget.kind){
 WorkflowKind.application=>'ReadCandidateApplication',
 WorkflowKind.job=>'ReadStaffJob',
 WorkflowKind.staffing=>api.role==AppRole.admin?'ReadStaffStaffing':'ReadEmployerStaffing',
 };
 String get frame=>switch(widget.kind){
 WorkflowKind.application=>'applicationDetail',WorkflowKind.job=>'jobReview',
 WorkflowKind.staffing=>api.role==AppRole.admin?'staffDetail':'employerDetail',
 };
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 setState((){busy=true;error=null;data=null;});
 try{
 final result=await api.call(read,path:{'id':widget.id}) as Json;
 if(mounted)setState(()=>data=result);
 // One application is returned without its advertisement's title; the list has it.
 if(widget.kind==WorkflowKind.application){try{final row=records(await api.call('ListCandidateApplications',query:{'limit':'50'})).where((r)=>r['id']==widget.id).firstOrNull;if(mounted&&row?['jobTitle']!=null)setState(()=>data={...result,'jobTitle':row!['jobTitle']});}catch(_){}}
 if(widget.kind==WorkflowKind.staffing){final name=await organizationName(api,result['organizationId']);if(mounted&&name!=null)setState(()=>organization=name);}
 }
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> run(String command)async{
  await Navigator.push(context,MaterialPageRoute(builder:(_)=>TransitionPage(api:api,id:widget.id,kind:widget.kind,command:command,snapshot:data!)));
  if(mounted)await load();
 }
 Future<void> edit(bool create)async{
 final done=await Navigator.push(context,MaterialPageRoute(builder:(_)=>JobEditor(api:api,snapshot:data!,create:create)));
 if(!mounted)return;
 if(done==true)ScaffoldMessenger.of(context).showSnackBar(SnackBar(content:Text(create?'حُفظت مسودة الإعلان. أرسلها للنشر من قسم الإعلانات.':'حُفظ تعديل الإعلان.')));
 await load();
 }
 @override Widget build(BuildContext context){
 final d=data;
 final actions=d==null?const <String>[]:workflowCommands(widget.kind,api.role,textValue(d['status'])).where((c)=>api.role!=AppRole.admin||api.hasPermission(commandPermission(widget.kind,c)??'')).toList();
 final fields=widget.kind==WorkflowKind.application?const {'status':'الحالة','createdAt':'تاريخ التقديم','updatedAt':'آخر تحديث'}:widget.kind==WorkflowKind.staffing?const {'title':'المسمى','headcount':'العدد','city':'المدينة','employmentType':'نوع الدوام','workMode':'نمط العمل','requirements':'المتطلبات','status':'الحالة','clarificationMessage':'ملاحظات الإدارة'}:const {'title':'المسمى','status':'الحالة','description':'الوصف','city':'المدينة','employmentType':'نوع الدوام','workMode':'نمط العمل','category':'التصنيف','minimumExperienceYears':'سنوات الخبرة','publishedAt':'تاريخ النشر','expiresAt':'ينتهي في'};
 return Scaffold(body:FigmaViewport(child:operationFrame(frame,ListView(padding:EdgeInsets.zero,children:[
 if(busy)const Center(child:CircularProgressIndicator()),
 if(error!=null)...[Text(error!),TextButton(onPressed:load,child:const Text('إعادة التحميل'))],
 if(d!=null)...[
 if(organization!=null)Card(child:ListTile(title:const Text('جهة العمل'),subtitle:Text(organization!))),
 for(final f in fields.entries)Card(child:ListTile(title:Text(f.value),subtitle:Text(f.key.endsWith('At')?dateText(d[f.key]):label(d[f.key])))),
 for(final command in actions)Padding(padding:const EdgeInsets.only(bottom:8),child:action(commandLabel(command),()=>run(command))),
 if(widget.kind==WorkflowKind.staffing&&(api.role==AppRole.employer||api.hasPermission('ReviewStaffing')))action('المراسلات',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffingMessagesPage(api:api,requestId:widget.id,readOnly:const ['Rejected','Cancelled'].contains(d['status']))))),
 if(widget.kind==WorkflowKind.staffing&&d['status']=='Approved'&&api.hasPermission('PrepareJob'))action('إعداد إعلان وظيفة',()=>edit(true)),
 if(widget.kind==WorkflowKind.job&&api.hasPermission('ManageApplications'))action('المرشحون',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffCandidatesPage(api:api,jobId:widget.id)))),
 for(final h in HistoryKind.values)
 if(((h==HistoryKind.candidateApplication&&widget.kind==WorkflowKind.application)||(h==HistoryKind.staffing&&widget.kind==WorkflowKind.staffing)||(h==HistoryKind.job&&widget.kind==WorkflowKind.job))&&historyAllowed(api,h))action('سجل تغييرات الحالة',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>WorkflowHistoryPage(api:api,id:widget.id,kind:h)))),
 if(widget.kind==WorkflowKind.application&&api.role==AppRole.candidate)action('المقابلات',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>InterviewPage(api:api,applicationId:widget.id,applicationStatus:textValue(d['status']))))),
 if(widget.kind==WorkflowKind.job&&const ['Draft','Pending','Published'].contains(d['status'])&&api.hasPermission('EditJob'))action('تعديل الإعلان',()=>edit(false)),
 ],
 ]),()=>Navigator.pop(context),subtitle:d==null?null:textValue(d['title']??d['jobTitle']??(d['job'] is Map?(d['job'] as Map)['title']:null)??'رقم الطلب: ${d['id']}'))));
 }
}
class TransitionPage extends StatefulWidget{
 final MobileApi api;final String id,command;final WorkflowKind kind;final Json snapshot;
 const TransitionPage({super.key,required this.api,required this.id,required this.kind,required this.command,required this.snapshot});
 @override State<TransitionPage> createState()=>_TransitionPageState();
}
class _TransitionPageState extends State<TransitionPage>{
 final reason=TextEditingController();
 late final TextEditingController title,count,city,requirements;
 late String employment;
 String? mode,error;bool busy=false,stale=false;
 bool get clarify=>widget.command=='Clarify';
 @override void initState(){super.initState();final d=widget.snapshot;
 title=TextEditingController(text:d['title'] as String?);
 count=TextEditingController(text:d['headcount']?.toString());
 city=TextEditingController(text:d['city'] as String?);
 requirements=TextEditingController(text:d['requirements'] as String?);
 employment=d['employmentType'] as String? ?? 'FullTime';mode=d['workMode'] as String?;
 }
 @override void dispose(){for(final c in [reason,title,count,city,requirements])c.dispose();super.dispose();}
 Future<void> submit()async{
 if(busy||stale)return;
 Json? details;
 if(clarify){
 final n=int.tryParse(count.text);
 if(title.text.trim().isEmpty||n==null||n<1||n>1000||requirements.text.trim().isEmpty||(city.text.trim().isEmpty&&mode!='Remote')){setState(()=>error='تحقق من تفاصيل الاحتياج');return;}
 details={'title':title.text.trim(),'headcount':n,'city':city.text.trim(),'requirements':requirements.text.trim(),'employmentType':employment,'workMode':mode};
 }
 if(widget.kind!=WorkflowKind.application&&reason.text.trim().isEmpty){setState(()=>error='سبب الإجراء مطلوب');return;}
 setState((){busy=true;error=null;});
 try{
 final payload=transitionPayload(widget.kind,widget.snapshot,widget.command,reason.text,details:details);
 await widget.api.call(workflowOperation(widget.kind,widget.api.role),path:{'id':widget.id},body:payload);
 if(mounted)Navigator.pop(context,true);
 }catch(e){if(mounted)setState((){error=msg(e);stale=e is ApiFailure&&e.status==409;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 String get frame=>widget.kind==WorkflowKind.application?'withdraw':widget.kind==WorkflowKind.job?(widget.command=='Close'?'jobClose':widget.command=='SubmitForPublication'?'jobPublish':'jobReviewDecision'):widget.api.role==AppRole.admin?(widget.snapshot['status']=='CancellationRequested'?'cancelDecision':'staffDecision'):clarify?'clarify':'cancelRequest';
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:operationFrame(frame,ListView(padding:EdgeInsets.zero,children:[
 Text(commandLabel(widget.command),style:Theme.of(context).textTheme.titleLarge),
 if(clarify)...[
 for(final entry in [(title,'المسمى',200),(count,'العدد',4),(city,'المدينة',120),(requirements,'المتطلبات',16000)])TextField(controller:entry.$1,maxLength:entry.$3,maxLines:entry.$1==requirements?4:1,keyboardType:entry.$1==count?TextInputType.number:null,enabled:!busy&&!stale,decoration:InputDecoration(labelText:entry.$2,suffixIcon:entry.$1==city?suggestionButton(city,knownCities,enabled:!busy&&!stale):null)),
 employmentPicker(employment,!busy&&!stale?(v)=>setState(()=>employment=v!):null),
 modePicker(mode,!busy&&!stale?(v)=>setState(()=>mode=v):null),
 ],
 if(widget.kind!=WorkflowKind.application)TextField(controller:reason,maxLength:widget.kind==WorkflowKind.job?1000:4000,enabled:!busy&&!stale,maxLines:clarify?3:1,decoration:InputDecoration(labelText:clarify?'توضيحك للإدارة':'سبب الإجراء')),
 if(error!=null)Text(error!),
 action(stale?'العودة لتحميل أحدث نسخة':busy?'جارٍ التنفيذ':'تأكيد الإجراء',stale?()=>Navigator.pop(context):busy?null:submit),
 if(!busy)TextButton(onPressed:()=>Navigator.pop(context),child:const Text('إلغاء')),
 ]),()=>Navigator.pop(context),subtitle:commandLabel(widget.command))));
}
const _employment=['FullTime','PartTime','Contract','Internship','Temporary'];
const _modes=['OnSite','Remote','Hybrid'];
Widget employmentPicker(String value,ValueChanged<String?>? change)=>DropdownButtonFormField<String>(initialValue:value,decoration:const InputDecoration(labelText:'نوع الدوام'),items:[for(final x in _employment)DropdownMenuItem(value:x,child:Text(label(x)))],onChanged:change);
Widget modePicker(String? value,ValueChanged<String?>? change)=>DropdownButtonFormField<String>(initialValue:value??'',decoration:const InputDecoration(labelText:'نمط العمل'),items:[const DropdownMenuItem(value:'',child:Text('غير مصنف')),for(final x in _modes)DropdownMenuItem(value:x,child:Text(label(x)))],onChanged:change==null?null:(v)=>change(v==''?null:v));

class JobEditor extends StatefulWidget{
 final MobileApi api;final Json snapshot;final bool create;
 const JobEditor({super.key,required this.api,required this.snapshot,required this.create});
 @override State<JobEditor> createState()=>_JobEditorState();
}
class _JobEditorState extends State<JobEditor>{
 late final TextEditingController title,description,city,category,experience;
 DateTime? expiry;
 final reason=TextEditingController();
 late String employment;String? mode,error;bool busy=false,stale=false;
 @override void initState(){super.initState();final d=widget.snapshot;
 title=TextEditingController(text:d['title'] as String?);description=TextEditingController(text:(d['description']??d['requirements']) as String?);
 city=TextEditingController(text:d['city'] as String?);category=TextEditingController(text:d['category'] as String?);
 experience=TextEditingController(text:d['minimumExperienceYears']?.toString());expiry=DateTime.tryParse(textValue(d['expiresAt']))?.toLocal();
 employment=d['employmentType'] as String? ?? 'FullTime';mode=d['workMode'] as String?;
 }
 @override void dispose(){for(final c in [title,description,city,category,experience,reason])c.dispose();super.dispose();}
 Future<void> pickExpiry()async{
 final today=DateUtils.dateOnly(DateTime.now()),current=expiry;
 final day=await showDatePicker(context:context,initialDate:current==null||current.isBefore(today)?today.add(const Duration(days:30)):current,firstDate:today,lastDate:DateTime(today.year+2,today.month,today.day));
 // The advertisement stays open until the end of the chosen day on this device.
 if(day!=null&&mounted)setState(()=>expiry=DateTime(day.year,day.month,day.day,23,59));
 }
 Future<void> submit()async{
 if(busy||stale)return;
 final years=int.tryParse(experience.text),end=expiry?.toUtc();
 if(title.text.trim().isEmpty||description.text.trim().isEmpty||reason.text.trim().isEmpty||(city.text.trim().isEmpty&&mode!='Remote')||experience.text.isNotEmpty&&(years==null||years<0||years>50)||end!=null&&!end.isAfter(DateTime.now())){setState(()=>error='تحقق من العنوان والوصف والمدينة وسبب الإجراء، ومن أن سنوات الخبرة بين 0 و50 وتاريخ الانتهاء في المستقبل.');return;}
 final details={'title':title.text.trim(),'description':description.text.trim(),'city':city.text.trim(),'employmentType':employment,'category':category.text.trim().isEmpty?null:category.text.trim(),'minimumExperienceYears':years,'workMode':mode,'expiresAt':end?.toIso8601String()};
 setState((){busy=true;error=null;});
 try{
 await widget.api.call(widget.create?'CreateStaffJob':'EditStaffJob',path:widget.create?{}:{'id':widget.snapshot['id']},body:{if(widget.create)'staffingRequestId':widget.snapshot['id'] else 'revision':widget.snapshot['revision'],'details':details,'reason':reason.text.trim()});
 if(mounted)Navigator.pop(context,true);
 }catch(e){if(mounted)setState((){error=msg(e);stale=e is ApiFailure&&e.status==409;});}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:operationFrame(widget.create?'jobCreate':'jobEdit',ListView(padding:EdgeInsets.zero,children:[
 for(final e in [(title,'عنوان الإعلان',200),(description,'الوصف والمتطلبات',16000),(city,'المدينة',120),(category,'التصنيف (اختياري)',120),(experience,'سنوات الخبرة (اختياري)',2),(reason,'سبب الإجراء',1000)])TextField(controller:e.$1,enabled:!busy&&!stale,maxLength:e.$3,maxLines:e.$1==description?5:1,keyboardType:e.$1==experience?TextInputType.number:null,decoration:InputDecoration(labelText:e.$2,suffixIcon:e.$1==city?suggestionButton(city,knownCities,enabled:!busy&&!stale):e.$1==category?suggestionButton(category,knownCategories,enabled:!busy&&!stale):null)),
 pickerField(title:'ينتهي الإعلان في (اختياري)',value:expiry==null?null:dateText(expiry!.toIso8601String(),time:false),onTap:busy||stale?null:pickExpiry,onClear:busy||stale?null:()=>setState(()=>expiry=null)),
 employmentPicker(employment,!busy&&!stale?(v)=>setState(()=>employment=v!):null),
 modePicker(mode,!busy&&!stale?(v)=>setState(()=>mode=v):null),
 if(error!=null)Text(error!),action(stale?'عودة لتحديث البيانات':busy?'جارٍ الحفظ':widget.create?'حفظ مسودة الإعلان':'حفظ التعديل',stale?()=>Navigator.pop(context):busy?null:submit),
 ]),()=>Navigator.pop(context))));
}

class ProfilePage extends StatefulWidget{
 final MobileApi api;const ProfilePage({super.key,required this.api});
 @override State<ProfilePage> createState()=>_ProfilePageState();
}
class _ProfilePageState extends State<ProfilePage>{
 final name=TextEditingController(),headline=TextEditingController(),city=TextEditingController(),summary=TextEditingController();
 Json? data;String? error;bool busy=true;
 @override void initState(){super.initState();load();}
 @override void dispose(){for(final c in [name,headline,city,summary])c.dispose();super.dispose();}
 void accept(Json d){data=Map<String,dynamic>.of(d);name.text=d['displayName'] as String? ?? '';headline.text=d['headline'] as String? ?? '';city.text=d['city'] as String? ?? '';summary.text=d['summary'] as String? ?? '';}
 Future<void> load()async{
 setState((){busy=true;error=null;data=null;});
 try{final d=await widget.api.call('ReadCandidateProfile');if(mounted)setState(()=>accept(d as Json));}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> editCollection(String kind)async{
 if(busy||data==null)return;
 final result=await Navigator.push<List<Json>>(context,MaterialPageRoute(builder:(_)=>ProfileEntriesPage(kind:kind,entries:records(data![kind]))));
 if(mounted&&result!=null)setState(()=>data![kind]=result);
 }
 Future<void> editSkills()async{
 if(busy||data==null)return;
 final result=await Navigator.push<Json>(context,MaterialPageRoute(builder:(_)=>ProfileSkillsPage(skills:(data!['skills'] as List).cast<String>(),preferences:Map<String,dynamic>.of(data!['preferences'] as Json))));
 if(mounted&&result!=null)setState((){data!['skills']=result['skills'];data!['preferences']=result['preferences'];});
 }
 Future<void> save()async{
 if(busy||data==null)return;
 if(name.text.trim().isEmpty){setState(()=>error='الاسم مطلوب');return;}
 setState((){busy=true;error=null;});
 try{
 final d=await widget.api.call('UpdateCandidateProfile',body:{'version':data!['version'],'displayName':name.text.trim(),'headline':headline.text.trim(),'city':city.text.trim(),'summary':summary.text.trim(),'experience':data!['experience'],'education':data!['education'],'skills':data!['skills'],'preferences':data!['preferences']});
 if(mounted){setState(()=>accept(d as Json));ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content:Text('تم الحفظ')));}
 }catch(e){if(mounted)setState((){error=msg(e);if(e is ApiFailure&&e.status==409)data=null;});}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:operationFrame('profile',ListView(padding:EdgeInsets.zero,children:[
 if(busy)const LinearProgressIndicator(),
 if(data!=null)...[
 for(final e in [(name,'الاسم',160),(headline,'المسمى',160),(city,'المدينة',120),(summary,'نبذة',4000)])TextField(controller:e.$1,enabled:!busy,maxLength:e.$3,maxLines:e.$1==summary?4:1,decoration:InputDecoration(labelText:e.$2,suffixIcon:e.$1==city?suggestionButton(city,knownCities,enabled:!busy):null)),
 action('حفظ التعديلات',busy?null:save),
 TextButton(onPressed:busy?null:()=>editCollection('experience'),child:const Text('الخبرات المهنية')),
 TextButton(onPressed:busy?null:()=>editCollection('education'),child:const Text('التعليم والشهادات')),
 TextButton(onPressed:busy?null:editSkills,child:const Text('المهارات وتفضيلات العمل')),
 TextButton(onPressed:busy?null:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>CvPage(api:widget.api))),child:const Text('إدارة السيرة الذاتية')),
 ],
 if(error!=null)...[Text(error!),if(data==null)TextButton(onPressed:busy?null:load,child:const Text('إعادة التحميل'))],
 ]),()=>Navigator.pop(context))));
}
class NotificationPage extends StatefulWidget{
 final MobileApi api;const NotificationPage({super.key,required this.api});
 @override State<NotificationPage> createState()=>_NotificationPageState();
}
class _NotificationPageState extends State<NotificationPage>{
 List<Json> items=[];Json? cursor;bool busy=false,unreadOnly=false;int? unreadCount;String? error;
 @override void initState(){super.initState();load();}
 Future<void> load({bool more=false})async{
 if(busy)return;setState((){busy=true;error=null;if(!more){items=[];cursor=null;}});
 try{final d=await widget.api.call('ListNotifications',query:{'limit':'20',if(unreadOnly)'unreadOnly':'true',if(more&&cursor!=null)...{'before':cursor!['createdAt'],'beforeId':cursor!['id']}}) as Json;
 if(mounted)setState((){final seen=items.map((x)=>x['id']).toSet();items.addAll(records(d).where((x)=>seen.add(x['id'])));cursor=d['next'] as Json?;unreadCount=d['unreadCount'] as int?;});}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> mark(List<Json> rows,{bool read=true})async{
 if(busy||rows.isEmpty)return;setState(()=>busy=true);
 try{for(final row in rows)await widget.api.call('MarkNotification',path:{'id':row['id']},body:{'read':read});}
 catch(e){if(mounted)setState(()=>error=msg(e));return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 Future<void> open(Json n)async{
 if(busy)return;
 final id=n['applicationId'];
 if(n['readAt']==null)await mark([n]);
 if(!mounted||id is! String)return;
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>WorkflowDetail(api:widget.api,id:id,kind:WorkflowKind.application)));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context){final unread=items.where((n)=>n['readAt']==null).toList();final content=ListView(padding:EdgeInsets.zero,children:[
 SwitchListTile(title:Text('غير المقروء فقط (${unreadCount??0})'),value:unreadOnly,onChanged:busy?null:(v){setState(()=>unreadOnly=v);load();}),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),if(!busy&&items.isEmpty&&error==null)const Text('لا توجد إشعارات'),
 if(unread.length>1)TextButton(onPressed:busy?null:()=>mark(unread),child:const Text('تعليم المعروض كمقروء')),
 for(final n in items)Card(child:ListTile(title:Text(textValue(n['body']),style:TextStyle(fontWeight:n['readAt']==null?FontWeight.w700:FontWeight.w400)),subtitle:Text(dateText(n['createdAt'])),
 onTap:busy||widget.api.role!=AppRole.candidate||n['applicationId'] is! String?null:()=>open(n),
 trailing:n['readAt']==null?TextButton(onPressed:busy?null:()=>mark([n]),child:const Text('تعليم كمقروء')):IconButton(tooltip:'تعليم كغير مقروء',icon:const Icon(Icons.mark_email_unread_outlined),onPressed:busy?null:()=>mark([n],read:false)))),
 if(cursor!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy?null:()=>load(),child:const Text('تحديث')),
 ]);final back=()=>Navigator.pop(context);return Scaffold(body:FigmaViewport(child:widget.api.role==AppRole.employer?employerFrame('employerNotifications',content,back):operationFrame('notifications',content,back)));}
}
