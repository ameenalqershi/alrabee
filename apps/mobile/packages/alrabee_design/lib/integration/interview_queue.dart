import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'recruitment.dart';

const interviewStatuses=['Invited','Confirmed','Declined','Cancelled','Completed'];
bool canReadQueue(MobileApi api)=>api.role==AppRole.admin&&api.signedIn&&api.hasPermission('CoordinateInterviews');
Map<String,dynamic> interviewQueueQuery(String? status,String? after){
 if(status!=null&&!interviewStatuses.contains(status))throw const FormatException('Interview status');
 return {if(status!=null)'status':status,if(after!=null)'after':after};
}
String? interviewQueueNext(List<Json> page){
 if(page.length>50)throw const FormatException('Interview page');
 return page.length==50?page.last['id'] as String:null;
}

class InterviewQueuePage extends StatefulWidget{
 final MobileApi api;
 const InterviewQueuePage({super.key,required this.api});
 @override State<InterviewQueuePage> createState()=>_InterviewQueuePageState();
}
class _InterviewQueuePageState extends State<InterviewQueuePage>{
 List<Json> rows=[];String? status,next,error;bool busy=false;
 MobileApi get api=>widget.api;
 @override void initState(){super.initState();load();}
 Future<void> load({bool more=false})async{
 if(!canReadQueue(api)||busy||more&&next==null)return;
 final cursor=more?next:null;
 setState((){busy=true;error=null;if(!more){rows=[];next=null;}});
 try{
 final page=records(await api.call('ReadInterviewQueue',query:interviewQueueQuery(status,cursor)));
 final newCursor=interviewQueueNext(page);
 if(cursor!=null&&newCursor==cursor)throw const FormatException('Repeated cursor');
 if(mounted)setState((){
 final seen=rows.map((r)=>r['id']).toSet();
 rows.addAll(page.where((r)=>seen.add(r['id'])));
 next=newCursor;
 });
 }catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> open(Json row)async{
 if(busy||!canReadQueue(api))return;
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>InterviewHistoryPage(api:api,applicationId:row['applicationId'],interviewId:row['id'])));
 if(mounted)await load();
 }
 Future<void> openApplication(Json row)async{
 if(busy||!canReadQueue(api)||!api.hasPermission('ManageApplications'))return;
 setState(()=>busy=true);
 try{
 final app=await api.call('ReadStaffApplication',path:{'id':row['applicationId']}) as Json;
 if(app['id']!=row['applicationId']||app['status'] is! String)throw const FormatException('Application');
 if(mounted)await Navigator.push(context,MaterialPageRoute(builder:(_)=>InterviewPage(api:api,applicationId:row['applicationId'],applicationStatus:app['status'])));
 }catch(e){if(mounted)setState(()=>error=msg(e));return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame('staffInterview',ListView(padding:EdgeInsets.zero,children:[
 if(!canReadQueue(api))const Text('لا تملك صلاحية الوصول')else...[
 DropdownButtonFormField<String>(initialValue:status??'',decoration:const InputDecoration(labelText:'حالة المقابلة'),items:[const DropdownMenuItem(value:'',child:Text('جميع الحالات')),for(final s in interviewStatuses)DropdownMenuItem(value:s,child:Text(interviewStatus(s)))],onChanged:busy?null:(v){setState(()=>status=v==''?null:v);load();}),
 const Text('ترتيب القائمة بحسب المؤشر الذي يدعمه الخادم، وليس بحسب أقرب موعد.'),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(!busy&&error==null&&rows.isEmpty)const Text('لا توجد مقابلات مطابقة'),
 for(final row in rows)Card(child:Padding(padding:const EdgeInsets.all(12),child:Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 Text(interviewStatus(row['status'])),Text(dateText(row['startsAt'],keepOffset:true)),Text(textValue(row['timeZone'])),
 Text('معرّف الطلب: ${textValue(row['applicationId'])}'),
 TextButton(onPressed:busy?null:()=>open(row),child:const Text('سجل المقابلة')),
 if(api.hasPermission('ManageApplications'))TextButton(onPressed:busy?null:()=>openApplication(row),child:const Text('إدارة مقابلات الطلب')),
 ]))),
 if(!api.hasPermission('ManageApplications'))const Text('إدارة مقابلات الطلب من هذا المسار تتطلب أيضًا صلاحية قراءة حالة الطلب.'),
 if(next!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث')),
 ],
 ]),()=>Navigator.pop(context),subtitle:'طابور المقابلات الإداري')));
}

class InterviewHistoryPage extends StatefulWidget{
 final MobileApi api;final String applicationId,interviewId;
 const InterviewHistoryPage({super.key,required this.api,required this.applicationId,required this.interviewId});
 @override State<InterviewHistoryPage> createState()=>_InterviewHistoryPageState();
}
class _InterviewHistoryPageState extends State<InterviewHistoryPage>{
 List<Json> rows=[];bool busy=false;String? error;
 MobileApi get api=>widget.api;
 bool get allowed=>api.signedIn&&(api.role==AppRole.candidate||canReadQueue(api));
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(!allowed||busy)return;
 setState((){busy=true;rows=[];error=null;});
 try{
 final result=records(await api.call(api.role==AppRole.admin?'ReadStaffInterviewHistory':'ReadCandidateInterviewHistory',path:{'id':widget.applicationId,'interview':widget.interviewId}));
 if(mounted)setState(()=>rows=result);
 }catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:recruitmentFrame(api.role==AppRole.admin?'staffInterview':'candidateInterview',ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(!busy&&error==null&&rows.isEmpty)const Text('لا توجد أحداث مسجلة'),
 for(final row in rows)Card(child:ListTile(title:Text(interviewStatus(row['status'])),subtitle:Text('${dateText(row['occurredAt'])} · ${row['actorRole']=='Staff'?'الإدارة':row['actorRole']=='Candidate'?'الباحث':textValue(row['actorRole'])}'),trailing:Text('#${textValue(row['revision'])}'))),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث السجل')),
 ],
 ]),()=>Navigator.pop(context),subtitle:'سجل تغييرات المقابلة')));
}
