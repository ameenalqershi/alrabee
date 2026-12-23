import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';

enum HistoryKind { candidateApplication, staffing, job }
const jobReadGrants=['PrepareJob','EditJob','PublishJob','CloseJob'];

bool historyAllowed(MobileApi api,HistoryKind kind)=>api.signedIn&&switch(kind){
 HistoryKind.candidateApplication=>api.role==AppRole.candidate,
 HistoryKind.staffing=>api.role==AppRole.admin&&api.hasPermission('ReviewStaffing'),
 HistoryKind.job=>api.role==AppRole.admin&&jobReadGrants.any(api.hasPermission),
};
String historyOperation(HistoryKind kind)=>switch(kind){
 HistoryKind.candidateApplication=>'HistoryCandidateApplication',
 HistoryKind.staffing=>'HistoryStaffing',
 HistoryKind.job=>'HistoryStaffJob',
};
/// Explicit projection keeps staff-only details out of candidate views.
Json historyProjection(HistoryKind kind,Json row)=> {
 'fromStatus':row['fromStatus'],'toStatus':row['toStatus'],'occurredAt':row['occurredAt'],
 if(kind!=HistoryKind.staffing)'revision':row['revision'],
 if(kind!=HistoryKind.candidateApplication)...{'reason':row['reason'],'actorUserId':row['actorUserId']},
 if(kind==HistoryKind.staffing)'actorKind':row['actorKind'],
 if(kind==HistoryKind.job)'action':row['action'],
};
class WorkflowHistoryPage extends StatefulWidget{
 final MobileApi api;final String id;final HistoryKind kind;
 const WorkflowHistoryPage({super.key,required this.api,required this.id,required this.kind});
 @override State<WorkflowHistoryPage> createState()=>_WorkflowHistoryPageState();
}
class _WorkflowHistoryPageState extends State<WorkflowHistoryPage>{
 List<Json> rows=[];String? error;bool busy=false;
 bool get allowed=>historyAllowed(widget.api,widget.kind);
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(!allowed||busy)return;
 setState((){busy=true;error=null;rows=[];});
 try{
 final data=records(await widget.api.call(historyOperation(widget.kind),path:{'id':widget.id}));
 if(mounted&&allowed)setState(()=>rows=data.map((r)=>historyProjection(widget.kind,r)).toList());
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 String get frame=>switch(widget.kind){
 HistoryKind.candidateApplication=>'applicationDetail',HistoryKind.staffing=>'staffDetail',HistoryKind.job=>'jobReview',
 };
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:operationFrame(frame,ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 const Text('سجل تغييرات الحالة كما ورد من الخادم'),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)Text(error!),
 if(!busy&&error==null&&rows.isEmpty)const Text('لا توجد أحداث مسجلة'),
 for(final r in rows)Card(child:Padding(padding:const EdgeInsets.all(12),child:Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 Text('${r['fromStatus']==null?'البداية':label(r['fromStatus'])} ← ${label(r['toStatus'])}'),
 Text(textValue(r['occurredAt'])),
 if(r['revision']!=null)Text('الإصدار: ${r['revision']}'),
 if(widget.kind!=HistoryKind.candidateApplication)...[
 if(r['action']!=null)Text('الإجراء: ${textValue(r['action'])}'),
 if(r['actorKind']!=null)Text('الدور: ${r['actorKind']=='Staff'?'الإدارة':r['actorKind']=='Employer'?'صاحب العمل':textValue(r['actorKind'])}'),
 if(r['actorUserId']!=null)Text('معرّف الفاعل: ${textValue(r['actorUserId'])}'),
 if(r['reason']!=null)Text('المبرر: ${textValue(r['reason'])}'),
 ],
 ]))),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث السجل')),
 ],
 ]),()=>Navigator.pop(context),subtitle:'سجل الحالة')));
}

const employerMetricLabels={'total':'إجمالي الاحتياجات','submitted':'مقدمة','underReview':'قيد المراجعة','needsInformation':'تحتاج معلومات','approved':'معتمدة','rejected':'مرفوضة','cancellationRequested':'طلبات إلغاء','cancelled':'ملغاة'};
Json employerDashboardProjection(Json data){
 final counts=data['staffing'];
 if(data['asOf'] is! String||DateTime.tryParse(data['asOf'])==null||counts is! Map||employerMetricLabels.keys.any((k)=>counts[k] is! int||(counts[k] as int)<0))throw const FormatException('Dashboard');
 return {'asOf':data['asOf'],'staffing':{for(final k in employerMetricLabels.keys)k:counts[k]}};
}
class EmployerDashboardPage extends StatefulWidget{
 final MobileApi api;
 const EmployerDashboardPage({super.key,required this.api});
 @override State<EmployerDashboardPage> createState()=>_EmployerDashboardPageState();
}
class _EmployerDashboardPageState extends State<EmployerDashboardPage>{
 List<Json> organizations=[];String? selected,error;Json? dashboard;bool busy=false;
 bool get allowed=>widget.api.signedIn&&widget.api.role==AppRole.employer;
 @override void initState(){super.initState();load(reloadOrganizations:true);}
 Future<void> load({bool reloadOrganizations=false})async{
 if(!allowed||busy)return;
 setState((){busy=true;error=null;dashboard=null;});
 try{
 if(reloadOrganizations){
 final rows=records(await widget.api.call('ListEmployerOrganizations'));
 if(!mounted||!allowed)return;
 setState((){organizations=rows;if(!rows.any((r)=>r['id']==selected))selected=null;});
 }
 final d=employerDashboardProjection(await widget.api.call('ReadEmployerDashboard',query:{if(selected!=null)'organization':selected}) as Json);
 if(mounted&&allowed)setState(()=>dashboard=d);
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(appBar:AppBar(title:const Text('مؤشرات الاحتياجات')),body:ListView(padding:const EdgeInsets.all(16),children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 const Text('إحصاءات الاحتياجات الخاصة بحسابك، دون بيانات المرشحين أو مؤشرات الإدارة.'),
 DropdownButtonFormField<String>(initialValue:selected??'',decoration:const InputDecoration(labelText:'جهة العمل'),items:[const DropdownMenuItem(value:'',child:Text('جميع جهاتي')),for(final org in organizations)DropdownMenuItem(value:org['id'] as String,child:Text(textValue(org['name'])))],onChanged:busy?null:(v){setState(()=>selected=v==''?null:v);load();}),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)Text(error!),
 if(dashboard!=null)...[
 Text('وقت تحديث البيانات: ${dashboard!['asOf']}'),
 for(final f in employerMetricLabels.entries)Card(child:ListTile(title:Text(f.value),trailing:Text(textValue(dashboard!['staffing'][f.key])))),
 ],
 TextButton(onPressed:busy?null:()=>load(reloadOrganizations:true),child:const Text('تحديث المؤشرات')),
 ],
 ]));
}
