import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'employer.dart';
import 'interview_queue.dart';
import 'documents.dart';
import 'pickers.dart';

const applicationStatuses=['Submitted','Review','Interview','Accepted','Rejected','Withdrawn'];
List<String> staffApplicationCommands(String status)=>switch(status){
 'Submitted'=>['BeginReview'],'Review'=>['MarkInterview','Reject'],'Interview'=>['Accept','Reject'],_=>[],
};
String recruitmentCommand(String command)=>const {
 'BeginReview':'بدء المراجعة','MarkInterview':'الانتقال إلى المقابلة','Accept':'قبول الطلب','Reject':'رفض الطلب',
 'Confirm':'تأكيد الحضور','Decline':'الاعتذار عن المقابلة','Cancel':'إلغاء الموعد','Complete':'تسجيل اكتمال المقابلة',
}[command]??command;
Json staffDecisionPayload(Json candidate,String command,String reason){
 final rev=candidate['revision'],status=candidate['status'];
 if(rev is! int||rev<0||!staffApplicationCommands(textValue(status)).contains(command)||reason.trim().isEmpty||reason.length>1000||reason.runes.any((r)=>r<32||r==127))throw const FormatException('Decision');
 return {'revision':rev,'command':command,'reason':reason.trim()};
}
Map<String,dynamic> candidateQuery(String? status,Json? cursor)=>{'limit':'20',if(status!=null)'status':status,if(cursor!=null)...{'before':cursor['submittedAt'],'beforeId':cursor['applicationId']}};

class StaffCandidatesPage extends StatefulWidget{
 final MobileApi api;final String jobId;
 const StaffCandidatesPage({super.key,required this.api,required this.jobId});
 @override State<StaffCandidatesPage> createState()=>_StaffCandidatesPageState();
}
class _StaffCandidatesPageState extends State<StaffCandidatesPage>{
 List<Json> items=[];Json? cursor;String? filter,error;bool busy=false;
 bool get permitted=>widget.api.hasPermission('ManageApplications');
 @override void initState(){super.initState();load();}
 Future<void> load({bool more=false})async{
 if(busy||!permitted)return;setState((){busy=true;error=null;if(!more){items=[];cursor=null;}});
 try{
 final r=await widget.api.call('ListStaffCandidates',path:{'job':widget.jobId},query:candidateQuery(filter,more?cursor:null)) as Json;
 if(mounted)setState((){final seen=items.map((x)=>x['applicationId']).toSet();items.addAll(records(r).where((x)=>seen.add(x['applicationId'])));cursor=r['next'] as Json?;});
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> open(Json c)async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffCandidatePage(api:widget.api,jobId:widget.jobId,applicationId:c['applicationId'])));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame('staffCandidates',ListView(padding:EdgeInsets.zero,children:[
 if(!permitted)const Text('لا تملك صلاحية إدارة المرشحين'),
 if(permitted)DropdownButtonFormField<String>(initialValue:filter??'',decoration:const InputDecoration(labelText:'حالة الطلب'),items:[const DropdownMenuItem(value:'',child:Text('كل الحالات')),for(final s in applicationStatuses)DropdownMenuItem(value:s,child:Text(label(s)))],onChanged:busy?null:(v){setState(()=>filter=v==''?null:v);load();}),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(!busy&&error==null&&items.isEmpty&&permitted)const Text('لا توجد طلبات لهذا الإعلان'),
 for(final c in items)Card(child:ListTile(title:Text(textValue(c['displayName'])),subtitle:Text('${label(c['status'])} · ${textValue(c['city'])}'),onTap:busy?null:()=>open(c))),
 if(cursor!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy||!permitted?null:()=>load(),child:const Text('تحديث')),
 ]),()=>Navigator.pop(context),subtitle:'الطلبات المرتبطة بهذا الإعلان فقط')));
}
class StaffCandidatePage extends StatefulWidget{
 final MobileApi api;final String jobId,applicationId;
 const StaffCandidatePage({super.key,required this.api,required this.jobId,required this.applicationId});
 @override State<StaffCandidatePage> createState()=>_StaffCandidatePageState();
}
class _StaffCandidatePageState extends State<StaffCandidatePage>{
 Json? detail;List<Json> history=[];String? error;bool busy=false;
 MobileApi get api=>widget.api;
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy||!api.hasPermission('ManageApplications'))return;setState((){busy=true;error=null;detail=null;history=[];});
 try{
 final d=await api.call('ReadStaffCandidate',path:{'job':widget.jobId,'application':widget.applicationId}) as Json;
 final c=d['candidate'] as Json;
 if(c['applicationId']!=widget.applicationId)throw const FormatException('Candidate mismatch');
 final h=records(await api.call('HistoryStaffApplication',path:{'id':widget.applicationId}));
 if(mounted)setState((){detail=d;history=h;});
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> decision(Json c,String command)async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffApplicationDecisionPage(api:api,candidate:c,applicationId:widget.applicationId,command:command)));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context){
 final d=detail,c=d?['candidate'] as Json?;
 return Scaffold(body:FigmaViewport(child:recruitmentFrame('staffCandidateDetail',ListView(padding:EdgeInsets.zero,children:[
 if(!api.hasPermission('ManageApplications'))const Text('لا تملك صلاحية إدارة المرشحين'),
 if(busy)const LinearProgressIndicator(),if(error!=null)...[Text(error!),TextButton(onPressed:load,child:const Text('إعادة التحميل'))],
 if(c!=null&&d!=null)...[
 for(final f in [('الاسم',c['displayName']),('المدينة',c['city']),('المسمى',d['headline']),('الحالة',label(c['status'])),('رسالة التقديم',d['coverLetter'])])Card(child:ListTile(title:Text(f.$1),subtitle:Text(textValue(f.$2)))),
 Text(d['hasConsentedCv']==true?'يوجد مستند سيرة بموافقة المرشح':'لا توجد موافقة متاحة على السيرة'),
 if(d['hasConsentedCv']==true&&api.hasPermission('ReadCandidateDocuments')&&documentNativeAvailable)action('معاينة السيرة الداخلية',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>CvDocumentPage(api:api,jobId:widget.jobId,applicationId:widget.applicationId,consent:true)))),
 if(api.hasPermission('ManageApplications'))action('التقييمات الداخلية',()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffEvaluationsPage(api:api,jobId:widget.jobId,applicationId:widget.applicationId,candidate:c)));if(mounted)await load();}),
 const Text('سجل القرارات الداخلي'),
 if(history.isEmpty)const Text('لا توجد قرارات مسجلة'),
 for(final h in history)Card(child:ListTile(title:Text(label(h['status']??h['toStatus'])),subtitle:Text('${h['reason']==null?'':'${textValue(h['reason'])} · '}${dateText(h['occurredAt'])}'))),
 for(final command in staffApplicationCommands(textValue(c['status'])))Padding(padding:const EdgeInsets.only(bottom:8),child:action(recruitmentCommand(command),()=>decision(c,command))),
 if(api.hasPermission('CoordinateInterviews'))action('المقابلات',()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>InterviewPage(api:api,applicationId:widget.applicationId,applicationStatus:textValue(c['status']))));if(mounted)await load();}),
 ],
 ]),()=>Navigator.pop(context),subtitle:c==null?'تفاصيل الطلب المحدد':textValue(c['displayName']))));
 }
}
class StaffApplicationDecisionPage extends StatefulWidget{
 final MobileApi api;final Json candidate;final String applicationId,command;
 const StaffApplicationDecisionPage({super.key,required this.api,required this.candidate,required this.applicationId,required this.command});
 @override State<StaffApplicationDecisionPage> createState()=>_StaffApplicationDecisionPageState();
}
class _StaffApplicationDecisionPageState extends State<StaffApplicationDecisionPage>{
 final reason=TextEditingController();bool busy=false,stale=false;String? error;
 @override void dispose(){reason.dispose();super.dispose();}
 Future<void> save()async{
 if(busy||stale||!widget.api.hasPermission('ManageApplications'))return;
 Json body;try{body=staffDecisionPayload(widget.candidate,widget.command,reason.text);}catch(_){setState(()=>error='أدخل مبرر القرار (حتى 1000 حرف، دون أسطر جديدة).');return;}
 setState((){busy=true;error=null;});
 try{await widget.api.call('DecideStaffApplication',path:{'id':widget.applicationId},body:body);if(mounted)Navigator.pop(context,true);}
 catch(e){if(mounted)setState((){error=msg(e);stale=e is ApiFailure&&e.status==409;});}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame('staffApplicationDecision',ListView(padding:EdgeInsets.zero,children:[
 Text(recruitmentCommand(widget.command)),
 const Text('مبرر القرار داخلي ولا يُعرض للباحث.'),
 TextField(controller:reason,maxLength:1000,enabled:!busy&&!stale,decoration:const InputDecoration(labelText:'مبرر القرار')),
 if(error!=null)Text(error!),
 action(stale?'عودة لتحميل أحدث نسخة':busy?'جارٍ الحفظ':'حفظ القرار',stale?()=>Navigator.pop(context):busy||!widget.api.hasPermission('ManageApplications')?null:save),
 TextButton(onPressed:busy?null:()=>Navigator.pop(context),child:const Text('عودة')),
 ]),()=>Navigator.pop(context),subtitle:'الإجراء الإداري المحدد')));
}

List<String> interviewCommands(AppRole role,Json interview,String applicationStatus,DateTime now){
 if(applicationStatus!='Interview')return [];
 final starts=DateTime.tryParse(textValue(interview['startsAt'])),duration=interview['durationMinutes'];
 if(starts==null||duration is! int)return [];
 final status=interview['status'];
 if(role==AppRole.candidate&&now.isBefore(starts))return [if(status=='Invited')'Confirm',if(status=='Invited'||status=='Confirmed')'Decline'];
 if(role==AppRole.admin)return [if(status=='Invited'||status=='Confirmed')'Cancel',if(status=='Confirmed'&&!now.isBefore(starts.add(Duration(minutes:duration))))'Complete'];
 return [];
}
String interviewStatus(dynamic status)=>const {'Invited':'دعوة مرسلة','Confirmed':'مؤكدة','Declined':'اعتذار','Cancelled':'ملغاة','Completed':'مكتملة'}[status]??textValue(status);
Json invitePayload({required String id,required String timestamp,required String zone,required int minutes,required String mode,required String instructions,required DateTime now}){
 final stamp=timestamp.trim(),z=zone.trim(),text=instructions.trim();
 final start=DateTime.tryParse(stamp);
 if(!RegExp(r'^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,6})?(?:Z|[+-]\d{2}:\d{2})$').hasMatch(stamp)||start==null||!start.isAfter(now)||start.isAfter(now.add(const Duration(days:180)))||minutes<15||minutes>180||z.length>100||!z.contains('/')||!const ['Remote','InPerson'].contains(mode)||text.isEmpty||text.length>1000)throw const FormatException('Interview appointment');
 return {'id':id,'startsAt':stamp,'durationMinutes':minutes,'timeZone':z,'mode':mode,'instructions':text};
}

class InterviewPage extends StatefulWidget{
 final MobileApi api;final String applicationId,applicationStatus;
 const InterviewPage({super.key,required this.api,required this.applicationId,required this.applicationStatus});
 @override State<InterviewPage> createState()=>_InterviewPageState();
}
class _InterviewPageState extends State<InterviewPage>{
 List<Json> items=[];String? error;bool busy=false;
 MobileApi get api=>widget.api;
 bool get staff=>api.role==AppRole.admin;
 bool get permitted=>api.role==AppRole.candidate||api.hasPermission('CoordinateInterviews');
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy||!permitted)return;setState((){busy=true;error=null;});
 try{final rows=records(await api.call(staff?'ReadStaffInterviews':'ReadCandidateInterviews',path:{'id':widget.applicationId}));if(mounted)setState(()=>items=rows);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> decide(Json i,String command)async{
 final ok=await showDialog<bool>(context:context,builder:(ctx)=>AlertDialog(title:Text(recruitmentCommand(command)),content:const Text('هل تؤكد هذا الإجراء؟'),actions:[TextButton(onPressed:()=>Navigator.pop(ctx,false),child:const Text('عودة')),TextButton(onPressed:()=>Navigator.pop(ctx,true),child:const Text('تأكيد'))]));
 if(!mounted||ok!=true||busy)return;
 setState(()=>busy=true);
 String? failure;
 try{await api.call(staff?'DecideInterview':'RespondInterview',path:{'id':widget.applicationId,'interview':i['id']},body:{'revision':i['revision'],'command':command});}
 catch(e){failure=msg(e);}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted){await load();if(mounted&&failure!=null)setState(()=>error=failure);}
 }
 Future<void> invite()async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>InviteInterviewPage(api:api,applicationId:widget.applicationId)));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame(staff?'staffInterview':'candidateInterview',ListView(padding:EdgeInsets.zero,children:[
 if(!permitted)const Text('لا تملك صلاحية الوصول'),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(!busy&&error==null&&items.isEmpty&&permitted)const Text('لا توجد مقابلات'),
 for(final i in items)Card(child:Padding(padding:const EdgeInsets.all(12),child:Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 Text(interviewStatus(i['status'])),Text('الموعد: ${appointmentText(i['startsAt'],i['timeZone'])}'),Text('المدة: ${textValue(i['durationMinutes'])} دقيقة'),Text(i['mode']=='Remote'?'عن بعد':'حضوري'),Text(textValue(i['instructions'])),
 TextButton(onPressed:busy||!permitted?null:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>InterviewHistoryPage(api:api,applicationId:widget.applicationId,interviewId:i['id']))),child:const Text('سجل المقابلة')),
 for(final c in interviewCommands(api.role,i,widget.applicationStatus,DateTime.now()))TextButton(onPressed:busy||!permitted?null:()=>decide(i,c),child:Text(recruitmentCommand(c))),
 ]))),
 if(staff&&permitted&&widget.applicationStatus=='Interview'&&!items.any((i)=>const ['Invited','Confirmed'].contains(i['status'])))action('إرسال دعوة مقابلة',busy?null:invite),
 TextButton(onPressed:busy||!permitted?null:load,child:const Text('تحديث')),
 ]),()=>Navigator.pop(context),subtitle:staff?'مقابلات الطلب المحدد':'دعوات من إدارة الربيع فقط')));
}
class InviteInterviewPage extends StatefulWidget{
 final MobileApi api;final String applicationId;
 const InviteInterviewPage({super.key,required this.api,required this.applicationId});
 @override State<InviteInterviewPage> createState()=>_InviteInterviewPageState();
}
class _InviteInterviewPageState extends State<InviteInterviewPage>{
 final minutes=TextEditingController(text:'30'),instructions=TextEditingController();
 DateTime? day;TimeOfDay time=const TimeOfDay(hour:10,minute:0);String zone='Asia/Aden';
 String mode='Remote';Json? pending;String? error;bool busy=false,conflict=false;
 @override void dispose(){for(final c in [minutes,instructions])c.dispose();super.dispose();}
 Future<void> pickDay()async{
 final today=DateUtils.dateOnly(DateTime.now());
 final d=await showDatePicker(context:context,initialDate:day??today.add(const Duration(days:1)),firstDate:today,lastDate:today.add(const Duration(days:179)));
 if(d!=null&&mounted)setState(()=>day=d);
 }
 Future<void> pickTime()async{
 final t=await showTimePicker(context:context,initialTime:time);
 if(t!=null&&mounted)setState(()=>time=t);
 }
 Future<void> submit()async{
 if(busy||conflict||!widget.api.hasPermission('CoordinateInterviews'))return;
 if(pending==null){try{pending=invitePayload(id:messageUuid(),timestamp:zonedTimestamp(day!,time,zone),zone:zone,minutes:int.parse(minutes.text),mode:mode,instructions:instructions.text,now:DateTime.now());}catch(_){setState(()=>error='اختر موعدًا في المستقبل خلال 180 يومًا، ومدة بين 15 و180 دقيقة، واكتب تعليمات اللقاء.');return;}}
 setState((){busy=true;error=null;});
 try{final r=await widget.api.call('InviteInterview',path:{'id':widget.applicationId},body:pending) as Json;if(r['id']!=pending!['id'])throw const FormatException('Invite receipt');if(mounted)Navigator.pop(context,true);}
 catch(e){if(mounted)setState((){error=msg(e);if(e is ApiFailure&&e.status==400)pending=null;if(e is ApiFailure&&e.status==409)conflict=true;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame('staffInterview',ListView(padding:EdgeInsets.zero,children:[
 pickerField(title:'تاريخ المقابلة',value:day==null?null:dayText(day!),onTap:busy||pending!=null?null:pickDay),
 pickerField(title:'وقت المقابلة',value:timeText(time),onTap:busy||pending!=null?null:pickTime,icon:Icons.schedule),
 DropdownButtonFormField<String>(initialValue:zone,decoration:const InputDecoration(labelText:'المنطقة الزمنية'),items:[for(final z in interviewZones.keys)DropdownMenuItem(value:z,child:Text(zoneText(z)))],onChanged:busy||pending!=null?null:(v)=>setState(()=>zone=v!)),
 for(final f in [(minutes,'المدة بالدقائق (15–180)',3),(instructions,'تعليمات اللقاء للمرشح',1000)])TextField(controller:f.$1,maxLength:f.$3,enabled:!busy&&pending==null,decoration:InputDecoration(labelText:f.$2)),
 DropdownButtonFormField<String>(initialValue:mode,items:const [DropdownMenuItem(value:'Remote',child:Text('عن بعد')),DropdownMenuItem(value:'InPerson',child:Text('حضوري'))],onChanged:busy||pending!=null?null:(v)=>setState(()=>mode=v!)),
 if(error!=null)Text(error!),
 action(conflict?'عودة وتحديث':pending==null?'إرسال الدعوة':'إعادة إرسال الدعوة نفسها',busy?null:conflict?()=>Navigator.pop(context):submit),
 TextButton(onPressed:busy?null:()=>Navigator.pop(context),child:const Text('عودة')),
 ]),()=>Navigator.pop(context),subtitle:'دعوة من إدارة الربيع')));
}


bool canEvaluate(Json candidate)=>const ['Review','Interview'].contains(candidate['status']);
Json evaluationPayload(Json candidate,String id,String note){
 final rev=candidate['revision'],value=note.trim();
 if(!canEvaluate(candidate)||rev is! int||rev<0||value.isEmpty||value.length>2000||value.runes.any((r)=>(r<32&&![9,10,13].contains(r))||(r>=127&&r<=159)||r==0xad||r==0x61c||(r>=0x200b&&r<=0x200f)||(r>=0x202a&&r<=0x202e)||(r>=0x2060&&r<=0x206f)||r==0xfeff))throw const FormatException('Evaluation');
 return {'evaluationId':id,'revision':rev,'note':value};
}
class StaffEvaluationsPage extends StatefulWidget{
 final MobileApi api;final String jobId,applicationId;final Json candidate;
 const StaffEvaluationsPage({super.key,required this.api,required this.jobId,required this.applicationId,required this.candidate});
 @override State<StaffEvaluationsPage> createState()=>_StaffEvaluationsPageState();
}
class _StaffEvaluationsPageState extends State<StaffEvaluationsPage>{
 final note=TextEditingController();List<Json> items=[];Json? pending;
 bool busy=false,conflict=false;String? error;
 bool get permitted=>widget.api.role==AppRole.admin&&widget.api.signedIn&&widget.api.hasPermission('ManageApplications');
 Map<String,String> get path=>{'job':widget.jobId,'application':widget.applicationId};
 @override void initState(){super.initState();load();}
 @override void dispose(){note.dispose();super.dispose();}
 Future<void> load()async{
 if(busy||!permitted)return;setState((){busy=true;error=null;});
 try{final rows=records(await widget.api.call('ListStaffEvaluations',path:path));if(mounted)setState(()=>items=rows);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> save()async{
 if(busy||conflict||!permitted||!canEvaluate(widget.candidate))return;
 try{pending??=evaluationPayload(widget.candidate,messageUuid(),note.text);}
 catch(_){setState(()=>error='أدخل ملاحظة داخلية صالحة حتى 2000 حرف');return;}
 setState((){busy=true;error=null;});
 try{
 final receipt=await widget.api.call('SaveStaffEvaluation',path:path,body:pending) as Json;
 if(receipt['id']!=pending!['evaluationId']||receipt['applicationRevision']!=pending!['revision']||receipt['note']!=pending!['note'])throw const FormatException('Evaluation receipt');
 if(mounted)setState((){pending=null;note.clear();});
 }catch(e){if(mounted)setState((){error=msg(e);if(e is ApiFailure&&e.status==400)pending=null;if(e is ApiFailure&&e.status==409)conflict=true;});return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame('staffApplicationDecision',ListView(padding:EdgeInsets.zero,children:[
 const Text('التقييمات الداخلية للطلب'),
 if(!permitted)const Text('لا تملك صلاحية الوصول'),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(permitted)...[
 for(final e in items)Card(child:ListTile(title:Text(textValue(e['note'])),subtitle:Text(dateText(e['createdAt'])))),
 if(items.isEmpty&&!busy&&error==null)const Text('لا توجد تقييمات'),
 if(canEvaluate(widget.candidate))...[
 const Text('ملاحظة داخلية يكتبها الموظف؛ لا ترسل للباحث ولا تغير حالة الطلب.'),
 TextField(controller:note,maxLength:2000,maxLines:3,enabled:!busy&&pending==null&&!conflict,decoration:const InputDecoration(labelText:'ملاحظة التقييم')),
 action(conflict?'عودة لتحميل أحدث نسخة':pending==null?'حفظ التقييم':'إعادة إرسال التقييم نفسه',busy?null:conflict?()=>Navigator.pop(context):save),
 ],
 TextButton(onPressed:busy?null:load,child:const Text('تحديث التقييمات')),
 ],
 ]),()=>Navigator.pop(context),subtitle:'سجل داخلي مستقل عن قرار الطلب')));
}
