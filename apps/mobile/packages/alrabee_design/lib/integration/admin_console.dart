import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'employer.dart' show organizationStatus;
import 'settings.dart' show reportCategories, receiptStatus, validReceiptId;
import 'workflow.dart';
import 'account_review.dart';

const dashboardPermissions=['ReviewStaffing','PublishJob','ManageApplications','CoordinateInterviews'];
List<String> consolePermissions(String kind)=>switch(kind){
 'dashboard'||'statistics'=>dashboardPermissions,
 'organizations'||'verification'||'organizationDetail'||'organizationDecision'=>['ReviewOrganizations'],
 'reports'||'reportDetail'||'reportDecision'=>['ReviewReports'],
 'audit'||'auditDetail'||'operations'=>['ReadAudit'],
 'privacyQueue'=>['ManagePrivacy'],
 'cancellations'=>['ReviewStaffing'],
 _=>throw ArgumentError.value(kind),
};
bool consoleAllowed(MobileApi api,String kind)=>api.role==AppRole.admin&&api.signedIn&&consolePermissions(kind).every(api.hasPermission);
String consoleOperation(String kind)=>switch(kind){
 'dashboard'||'statistics'=>'ReadStaffDashboard',
 'organizations'||'verification'=>'ListStaffOrganizations',
 'reports'=>'ListReports','audit'=>'ListAudit',
 'privacyQueue'=>'ListErasureRequests','operations'=>'ReadOperationsStatus',
 'cancellations'=>'ListStaffStaffing',_=>throw ArgumentError.value(kind),
};
List<String> organizationTransitions(String state)=>switch(state){
 'Pending'=>['Verified','Suspended'],'Verified'=>['Suspended'],'Suspended'=>['Pending'],_=>[],
};
List<String> reportTransitions(String state)=>switch(state){
 'Submitted'=>['BeginReview','Dismiss'],'Review'=>['Resolve','Dismiss'],_=>[],
};
String decisionLabel(String value)=>const {'Verified':'توثيق','Suspended':'تعليق الجهة','Pending':'إعادة للمراجعة','BeginReview':'بدء المراجعة','Resolve':'معالجة البلاغ','Dismiss':'رفض البلاغ'}[value]??value;
Json consoleDecision(String kind,Json row,String command,String reason){
 final org=kind=='organizationDecision';
 final version=row[org?'version':'revision'];
 final valid=org?organizationTransitions(textValue(row['status'])):reportTransitions(textValue(row['status']));
 final r=reason.trim();
 if(version is! int||version<(org?1:0)||!valid.contains(command)||r.isEmpty||r.length>(org?1000:2000)||r.runes.any((c)=>c<32||c>=127&&c<=159))throw const FormatException('Decision');
 return {org?'version':'revision':version,org?'status':'command':command,'reason':r};
}
Map<String,dynamic>? consoleNext(String kind,dynamic data){
 if(data is List){
  final rows=records(data);
  return ['organizations','verification','cancellations'].contains(kind)&&rows.length==50?{'after':rows.last['id']}:null;
 }
 final next=(data as Json)['next'];
 if(next==null)return null;
 if(kind=='reports')return {'after':next};
 if(kind=='audit')return {'before':next['occurredAt'],'beforeId':next['id']};
 return null;
}
List<Json> consoleRows(String kind,List<Json> rows)=>switch(kind){
 'verification'=>rows.where((x)=>x['status']=='Pending').toList(),
 'cancellations'=>rows.where((x)=>x['status']=='CancellationRequested').toList(),_=>rows,
};
const metricFields={'staffing':{'total':'إجمالي الاحتياجات','submitted':'مقدمة','underReview':'قيد المراجعة','needsInformation':'تحتاج معلومات','approved':'معتمدة','rejected':'مرفوضة','cancellationRequested':'طلبات إلغاء','cancelled':'ملغاة'},'advertisements':{'total':'إجمالي الإعلانات','draft':'مسودات','pending':'قيد النشر','published':'منشورة','closed':'مغلقة','rejected':'مرفوضة','publiclyVisible':'ظاهرة للعامة'},'applications':{'total':'إجمالي الطلبات','submitted':'مقدمة','review':'قيد المراجعة','interview':'مقابلة','accepted':'مقبولة','rejected':'مرفوضة','withdrawn':'مسحوبة'},'interviews':{'total':'إجمالي المقابلات','invited':'دعوات','confirmed':'مؤكدة','declined':'اعتذار','cancelled':'ملغاة','completed':'مكتملة'}};
class AdminConsolePage extends StatefulWidget{
 final MobileApi api;final String kind;
 const AdminConsolePage({super.key,required this.api,required this.kind});
 @override State<AdminConsolePage> createState()=>_AdminConsolePageState();
}
class _AdminConsolePageState extends State<AdminConsolePage>{
 List<Json> rows=[];Map<String,dynamic>? next;Json? summary;
 bool busy=false;String? error,status;
 final target=TextEditingController(),actionFilter=TextEditingController();
 String? appliedTarget,appliedAction;
 String get kind=>widget.kind;
 bool get permitted=>consoleAllowed(widget.api,kind);
 bool get stats=>['dashboard','statistics','operations'].contains(kind);
 @override void initState(){super.initState();load();}
 @override void dispose(){target.dispose();actionFilter.dispose();super.dispose();}
 Future<void> load({bool more=false})async{
 if(!permitted||busy||more&&next==null)return;
 if(!more&&kind=='audit'){
 final t=target.text.trim(),a=actionFilter.text.trim();
 if(t.isNotEmpty&&!validReceiptId(t)||a.length>128){setState(()=>error='تحقق من معرف الهدف والإجراء');return;}
 appliedTarget=t.isEmpty?null:t;appliedAction=a.isEmpty?null:a;
 }
 setState((){busy=true;error=null;if(!more){rows=[];next=null;summary=null;}});
 try{
 final result=await widget.api.call(consoleOperation(kind),query:{if(kind=='reports')...{'limit':'20',if(status!=null)'status':status},if(kind=='audit')...{'limit':'20',if(appliedTarget!=null)'target':appliedTarget,if(appliedAction!=null)'action':appliedAction},if(more)...next!});
 if(mounted)setState((){
 if(stats){summary=result as Json;return;}
 final raw=records(result),selected=consoleRows(kind,raw);
 final seen=rows.map((x)=>x['id']??(x['request'] as Json?)?['id']).toSet();
 rows.addAll(selected.where((x)=>seen.add(x['id']??(x['request'] as Json?)?['id'])));
 next=consoleNext(kind,result);
 });
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> open(Json row)async{
 if(!permitted||busy)return;
 Widget? page;
 if(['organizations','verification'].contains(kind))page=ConsoleDetail(api:widget.api,kind:'organizationDetail',row:row);
 if(kind=='reports')page=ConsoleDetail(api:widget.api,kind:'reportDetail',row:row);
 if(kind=='privacyQueue')page=PrivacyReviewPage(api:widget.api,row:row);
 if(kind=='audit')page=ConsoleDetail(api:widget.api,kind:'auditDetail',row:row);
 if(kind=='cancellations')page=WorkflowDetail(api:widget.api,id:row['id'],kind:WorkflowKind.staffing);
 if(page!=null){await Navigator.push(context,MaterialPageRoute(builder:(_)=>page!));if(mounted&&kind!='audit')await load();}
 }
 String title(Json row)=>switch(kind){
 'organizations'||'verification'=>textValue(row['name']),
 'reports'=>reportCategories[row['category']]??textValue(row['category']),
 'audit'=>actionText(row['action']),
 'privacyQueue'=>'طلب محو حساب · ${receiptStatus((row['request'] as Json)['status'])}',
 _=>textValue(row['title']),
 };
 String subtitle(Json row)=>switch(kind){
 'organizations'||'verification'=>organizationStatus(row['status']),
 'reports'=>'${receiptStatus(row['status'])} · ${dateText(row['createdAt'])}',
 'audit'=>dateText(row['occurredAt']),
 'privacyQueue'=>textValue((row['request'] as Json)['id']),
 _=>label(row['status']),
 };
 Widget metrics(Json d)=>Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 if(kind=='operations')...[
 for(final f in {'pendingNotifications':'إشعارات معلقة','failedNotifications':'إشعارات فاشلة','expiredAdvertisements':'إعلانات منتهية'}.entries)ListTile(title:Text(f.value),trailing:Text(textValue(d[f.key]))),
 const Text('العمليات الخلفية',style:TextStyle(fontWeight:FontWeight.w700)),if(records(d['workers']).isEmpty)const Text('لم تُسجّل أي عملية خلفية بعد.'),
 for(final w in records(d['workers']))Card(child:ListTile(title:Text(const {'job-expiration':'إغلاق الإعلانات المنتهية'}[w['name']]??textValue(w['name'])),subtitle:Text('آخر نجاح: ${w['lastSuccess']==null?'لا يوجد':dateText(w['lastSuccess'])} · إخفاقات متتالية: ${textValue(w['consecutiveFailures'])}'))),
 ]else...[
 Text('وقت تحديث المؤشرات: ${dateText(d['asOf'])}'),
 for(final group in metricFields.entries)Card(child:Column(children:[for(final f in group.value.entries)ListTile(title:Text(f.value),trailing:Text(textValue(d[group.key] is Map?d[group.key][f.key]:null)))])),
 ],
 ]);
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:consoleFrame(kind,ListView(padding:EdgeInsets.zero,children:[
 if(!permitted)const Text('لا تملك صلاحية الوصول'),
 if(permitted&&kind=='reports')DropdownButtonFormField<String>(initialValue:status??'',items:[const DropdownMenuItem(value:'',child:Text('كل الحالات')),for(final s in ['Submitted','Review','Resolved','Dismissed'])DropdownMenuItem(value:s,child:Text(receiptStatus(s)))],onChanged:busy?null:(v){setState(()=>status=v==''?null:v);load();}),
 if(permitted&&kind=='audit')...[
 TextField(controller:target,decoration:const InputDecoration(labelText:'معرف الهدف (اختياري)')),
 TextField(controller:actionFilter,maxLength:128,decoration:const InputDecoration(labelText:'اسم الإجراء (اختياري)')),
 action('بحث في التدقيق',busy?null:()=>load()),
 ],
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(summary!=null)metrics(summary!),
 if(!stats&&permitted&&!busy&&rows.isEmpty&&error==null)Text(next==null?'لا توجد نتائج':'لا توجد نتائج مطابقة في الصفحات المحملة'),
 for(final r in rows)Card(child:ListTile(title:Text(title(r)),subtitle:Text(subtitle(r)),onTap:()=>open(r))),
 if(kind=='privacyQueue'&&permitted)const Text('تعرض هذه القائمة طلبات المحو المعلقة فقط. افتح الطلب لمراجعة القرار وتأكيده.'),
 if(next!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy||!permitted?null:()=>load(),child:const Text('تحديث')),
 ]),()=>Navigator.pop(context))));
}
class ConsoleDetail extends StatefulWidget{
 final MobileApi api;final String kind;final Json row;
 const ConsoleDetail({super.key,required this.api,required this.kind,required this.row});
 @override State<ConsoleDetail> createState()=>_ConsoleDetailState();
}
class _ConsoleDetailState extends State<ConsoleDetail>{
 List<Json> history=[];String? error;bool busy=false;
 bool get allowed=>consoleAllowed(widget.api,widget.kind);
 @override void initState(){super.initState();if(widget.kind=='reportDetail'&&allowed)load();}
 Future<void> load()async{
 setState(()=>busy=true);
 try{final r=records(await widget.api.call('HistoryReport',path:{'id':widget.row['id']}));if(mounted)setState(()=>history=r);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> decide(String cmd)async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>ConsoleDecisionPage(api:widget.api,kind:widget.kind=='organizationDetail'?'organizationDecision':'reportDecision',row:widget.row,command:cmd)));
 if(mounted)Navigator.pop(context,true);
 }
 @override Widget build(BuildContext context){
 final d=widget.row,k=widget.kind;
 final fields=switch(k){
 'organizationDetail'=>const {'name':'اسم الجهة','status':'الحالة','contactEmail':'البريد المهني','contactPhone':'الهاتف','city':'المدينة','sector':'القطاع','summary':'النبذة','website':'الموقع','publicListing':'طلبت الظهور في الدليل','createdAt':'تاريخ التسجيل'},
 'reportDetail'=>const {'id':'رقم البلاغ','jobId':'معرف الإعلان','category':'التصنيف','description':'الوصف','status':'الحالة','createdAt':'تاريخ البلاغ'},
 _=>const {'id':'معرف الحدث','action':'الإجراء','actorUserId':'الفاعل','targetId':'الهدف','organizationId':'الجهة','occurredAt':'التاريخ'},
 };
 final commands=k=='organizationDetail'?organizationTransitions(textValue(d['status'])):k=='reportDetail'?reportTransitions(textValue(d['status'])):const <String>[];
 return Scaffold(body:FigmaViewport(child:consoleFrame(k,ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول'),
 if(allowed)...[
 for(final f in fields.entries)ListTile(title:Text(f.value),subtitle:Text(f.key.endsWith('At')?dateText(d[f.key]):f.key=='status'?(k=='organizationDetail'?organizationStatus(d[f.key]):receiptStatus(d[f.key])):const {'contactPhone','contactEmail','website'}.contains(f.key)?ltr(d[f.key]):f.key=='category'?(reportCategories[d[f.key]]??textValue(d[f.key])):f.key=='action'?actionText(d[f.key]):f.key=='publicListing'?(d[f.key]==true?'نعم':'لا'):textValue(d[f.key]))),
 if(k=='reportDetail')...[
 const Text('سجل القرارات'),if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 for(final h in history)ListTile(title:Text(actionText(h['action'])),subtitle:Text('${textValue(h['reason'])} · ${dateText(h['occurredAt'])}')),
 ],
 for(final c in commands)action(decisionLabel(c),busy?null:()=>decide(c)),
 ],
 ]),()=>Navigator.pop(context))));
 }
}
class ConsoleDecisionPage extends StatefulWidget{
 final MobileApi api;final String kind,command;final Json row;
 const ConsoleDecisionPage({super.key,required this.api,required this.kind,required this.row,required this.command});
 @override State<ConsoleDecisionPage> createState()=>_ConsoleDecisionPageState();
}
class _ConsoleDecisionPageState extends State<ConsoleDecisionPage>{
 final reason=TextEditingController();bool busy=false,stale=false;String? error;
 @override void dispose(){reason.dispose();super.dispose();}
 Future<void> save()async{
 if(busy||stale||!consoleAllowed(widget.api,widget.kind))return;
 Json payload;try{payload=consoleDecision(widget.kind,widget.row,widget.command,reason.text);}catch(_){setState(()=>error='أدخل مبررًا صالحًا للقرار');return;}
 setState(()=>busy=true);
 try{await widget.api.call(widget.kind=='organizationDecision'?'ReviewStaffOrganization':'DecideReport',path:{'id':widget.row['id']},body:payload);if(mounted)Navigator.pop(context,true);}
 catch(e){if(mounted)setState((){error=msg(e);stale=e is ApiFailure&&e.status==409||e is! ApiFailure||e.status==0||e.status>=500;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:consoleFrame(widget.kind,ListView(padding:EdgeInsets.zero,children:[
 Text(decisionLabel(widget.command)),
 TextField(controller:reason,maxLength:widget.kind=='organizationDecision'?1000:2000,enabled:!busy&&!stale,decoration:const InputDecoration(labelText:'مبرر القرار')),
 if(error!=null)Text(error!),
 action(stale?'عودة لتحميل أحدث نسخة':'حفظ القرار',stale?()=>Navigator.pop(context):busy||!consoleAllowed(widget.api,widget.kind)?null:save),
 ]),()=>Navigator.pop(context))));
}
