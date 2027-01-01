import 'dart:math';
import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'account.dart';
import 'pickers.dart';

String organizationStatus(dynamic v)=>switch(v){
 'Pending'=>'بانتظار مراجعة الإدارة','Verified'=>'موثقة','Suspended'=>'موقوفة',_=>textValue(v),
};
Json organizationPayload({required String name,required String email,required String phone,required String city,required String website,int? version,String? sector,String? summary,bool publicListing=false}){
 name=name.trim();email=email.trim();phone=normalizePhone(phone);city=city.trim();website=website.trim();
 sector=sector?.trim()??'';summary=summary?.trim()??'';
 if(sector.length>80||summary.length>600)throw const FormatException('Organization');
 final url=website.isEmpty?null:Uri.tryParse(website);
 if(name.isEmpty||name.length>200||!validEmail(email)||!RegExp(r'^\+[1-9][0-9]{6,14}$').hasMatch(phone)||city.isEmpty||city.length>120||website.length>500||(website.isNotEmpty&&(url==null||url.scheme!='https'||url.host.isEmpty||url.userInfo.isNotEmpty))||(version!=null&&version<1))throw const FormatException('Organization');
 return {'name':name,'contactEmail':email,'contactPhone':phone,'city':city,'website':website.isEmpty?null:website,'sector':sector.isEmpty?null:sector,'summary':summary.isEmpty?null:summary,'publicListing':publicListing,if(version!=null)'version':version};
}
String messageUuid(){
 final random=Random.secure();
 final bytes=List.generate(16,(_)=>random.nextInt(256));
 bytes[6]=(bytes[6]&15)|64;bytes[8]=(bytes[8]&63)|128;
 final hex=bytes.map((b)=>b.toRadixString(16).padLeft(2,'0')).join();
 return '${hex.substring(0,8)}-${hex.substring(8,12)}-${hex.substring(12,16)}-${hex.substring(16,20)}-${hex.substring(20)}';
}
class MessageDraft{
 final String id,body;
 MessageDraft(String text):id=messageUuid(),body=text.trim(){
 if(body.isEmpty||body.length>2000)throw const FormatException('Message');
 }
 Json get payload=>{'id':id,'body':body};
}
String messageOperation(AppRole role,{required bool send}){
 if(role==AppRole.candidate)throw const ApiFailure(403);
 return role==AppRole.admin?(send?'SendStaffMessage':'ReadStaffMessages'):(send?'SendEmployerMessage':'ReadEmployerMessages');
}

class OrganizationsPage extends StatefulWidget{
 final MobileApi api;const OrganizationsPage({super.key,required this.api});
 @override State<OrganizationsPage> createState()=>_OrganizationsPageState();
}
class _OrganizationsPageState extends State<OrganizationsPage>{
 bool busy=false;String? error;List<Json> items=[];
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy)return;setState((){busy=true;error=null;});
 try{final r=await widget.api.call('ListEmployerOrganizations');if(mounted)setState(()=>items=records(r));}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> edit([Json? item])async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>OrganizationEditor(api:widget.api,item:item)));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:employerFrame('organization',ListView(padding:EdgeInsets.zero,children:[
 action('إضافة جهة عمل',busy?null:()=>edit()),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(!busy&&items.isEmpty&&error==null)const Text('لا توجد جهات عمل مسجلة'),
 for(final item in items)Card(child:ListTile(title:Text(textValue(item['name'])),subtitle:Text([organizationStatus(item['status']),if(item['publicListing']==true)item['status']=='Verified'?'ظاهرة في الدليل':'ستظهر في الدليل بعد التوثيق'].join(' · ')),trailing:TextButton(onPressed:busy||item['status']=='Suspended'?null:()=>edit(item),child:const Text('تعديل')))),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث')),
 ]),()=>Navigator.pop(context),subtitle:'جهات العمل الخاصة بحسابك')));
}
class OrganizationEditor extends StatefulWidget{
 final MobileApi api;final Json? item;
 const OrganizationEditor({super.key,required this.api,this.item});
 @override State<OrganizationEditor> createState()=>_OrganizationEditorState();
}
class _OrganizationEditorState extends State<OrganizationEditor>{
 final name=TextEditingController(),email=TextEditingController(),phone=TextEditingController(),city=TextEditingController(),website=TextEditingController(),sector=TextEditingController(),summary=TextEditingController();
 bool publicListing=false;
 bool busy=false,stale=false,uncertain=false;String? error;
 @override void initState(){super.initState();final d=widget.item;
 name.text=d?['name']??'';email.text=d?['contactEmail']??'';phone.text=d?['contactPhone']??'';city.text=d?['city']??'';website.text=d?['website']??'';sector.text=d?['sector']??'';summary.text=d?['summary']??'';publicListing=d?['publicListing']==true;
 }
 @override void dispose(){for(final c in [name,email,phone,city,website,sector,summary])c.dispose();super.dispose();}
 Future<void> save()async{
 if(busy||stale||uncertain)return;
 Json body;
 try{body=organizationPayload(name:name.text,email:email.text,phone:phone.text,city:city.text,website:website.text,sector:sector.text,summary:summary.text,publicListing:publicListing,version:widget.item?['version'] as int?);}
 catch(_){setState(()=>error='تحقق من الاسم والبريد والهاتف الدولي والمدينة ورابط HTTPS الاختياري.');return;}
 setState((){busy=true;error=null;});
 try{
 await widget.api.call(widget.item==null?'CreateEmployerOrganization':'UpdateEmployerOrganization',path:widget.item==null?{}:{'id':widget.item!['id']},body:body);
 if(mounted)Navigator.pop(context,true);
 }catch(e){if(mounted)setState((){error=msg(e);stale=e is ApiFailure&&e.status==409;uncertain=e is! ApiFailure||(e.status==0||e.status>=500);});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:employerFrame('organization',ListView(padding:EdgeInsets.zero,children:[
 if(widget.item?['status']=='Verified')const Text('أي تعديل يعيد الجهة إلى المراجعة، وتُخفى إعلاناتها المنشورة ويتوقف ظهورها في الدليل حتى يعاد توثيقها.'),
 for(final f in [(name,'اسم جهة العمل',200),(sector,'القطاع (اختياري)',80),(email,'البريد المهني',254),(phone,'الهاتف الدولي + رمز الدولة',20),(city,'المدينة',120),(website,'الموقع HTTPS (اختياري)',500),(summary,'نبذة عن الجهة (اختياري)',600)])TextField(controller:f.$1,maxLength:f.$3,maxLines:f.$1==summary?3:1,enabled:!busy&&!stale&&!uncertain,decoration:InputDecoration(labelText:f.$2,suffixIcon:f.$1==city?suggestionButton(city,knownCities,enabled:!busy&&!stale&&!uncertain):null)),
 SwitchListTile(contentPadding:EdgeInsets.zero,title:const Text('إظهار الجهة في دليل الشركات العام'),subtitle:const Text('يظهر الاسم والقطاع والمدينة والنبذة والإعلانات المفتوحة بعد توثيق الجهة.'),value:publicListing,onChanged:busy||stale||uncertain?null:(v)=>setState(()=>publicListing=v)),
 if(error!=null)Text(error!),
 if(stale||uncertain)...[const Text('أعد تحميل قائمة الجهات قبل أي محاولة جديدة.'),action('عودة وتحديث',()=>Navigator.pop(context))]else action(busy?'جارٍ الحفظ':'حفظ بيانات جهة العمل',busy?null:save),
 TextButton(onPressed:busy?null:()=>Navigator.pop(context),child:const Text('عودة')),
 ]),()=>Navigator.pop(context),subtitle:widget.item==null?'جهة عمل جديدة':'تعديل بيانات جهة العمل')));
}

class StaffingMessagesPage extends StatefulWidget{
 final MobileApi api;final String requestId;final bool readOnly;
 const StaffingMessagesPage({super.key,required this.api,required this.requestId,this.readOnly=false});
 @override State<StaffingMessagesPage> createState()=>_StaffingMessagesPageState();
}
class _StaffingMessagesPageState extends State<StaffingMessagesPage>{
 final composer=TextEditingController();
 List<Json> items=[];String? cursor,error;bool busy=false;MessageDraft? pending;bool conflict=false;
 @override void initState(){super.initState();load();}
 @override void dispose(){composer.dispose();super.dispose();}
 bool get permitted=>widget.api.role==AppRole.employer||(widget.api.role==AppRole.admin&&widget.api.hasPermission('ReviewStaffing'));
 Future<void> load({bool more=false})async{
 if(busy||!permitted)return;setState((){busy=true;error=null;});
 try{
 final result=await widget.api.call(messageOperation(widget.api.role,send:false),path:{'id':widget.requestId},query:{'limit':'20',if(more&&cursor!=null)'after':cursor}) as Json;
 if(mounted)setState((){
 final rows=records(result);
 if(!more)items=[];
 final seen=items.map((x)=>x['id']).toSet();
 items.addAll(rows.where((x)=>seen.add(x['id'])));
 cursor=result['next'] as String?;
 if(pending!=null&&items.any((r)=>r['id']==pending!.id&&r['body']==pending!.body&&r['senderRole']==(widget.api.role==AppRole.admin?'Staff':'Employer'))){pending=null;composer.clear();conflict=false;}
 });
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> send()async{
 if(busy||!permitted||conflict||widget.readOnly)return;
 if(pending==null){try{pending=MessageDraft(composer.text);}catch(_){setState(()=>error='الرسالة مطلوبة وبحد أقصى 2000 حرف.');return;}}
 setState((){busy=true;error=null;});
 try{
 final r=await widget.api.call(messageOperation(widget.api.role,send:true),path:{'id':widget.requestId},body:pending!.payload) as Json;
 if(r['id']!=pending!.id||r['requestId']!=widget.requestId)throw const FormatException('Message receipt');
 if(mounted){setState((){pending=null;composer.clear();});}
 }catch(e){if(mounted)setState((){
 error=msg(e);
 if(e is ApiFailure&&e.status==400)pending=null;
 if(e is ApiFailure&&e.status==409)conflict=true;
 });return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:employerFrame(widget.api.role==AppRole.admin?'staffMessages':'messages',Column(children:[
 if(busy)const LinearProgressIndicator(),
 if(!permitted)const Text('لا تملك صلاحية المراسلة'),
 if(error!=null)Text(error!),
 Expanded(child:ListView(padding:EdgeInsets.zero,children:[
 if(!busy&&items.isEmpty&&error==null&&permitted)const Text('لا توجد رسائل'),
 for(final m in items)Card(child:ListTile(title:Text(textValue(m['body'])),subtitle:Text('${m['senderRole']=='Employer'?'جهة العمل':'إدارة الربيع'} · ${dateText(m['createdAt'])}'))),
 if(cursor!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy||!permitted?null:()=>load(),child:const Text('تحديث الرسائل')),
 ])),
 if(permitted&&widget.readOnly)const Text('هذا الطلب للقراءة فقط.'),
 if(permitted&&!widget.readOnly)...[
 TextField(controller:composer,maxLength:2000,maxLines:2,enabled:!busy&&pending==null,decoration:const InputDecoration(labelText:'رسالة جديدة')),
 if(conflict)const Text('تعارض في الرسالة. حدّث السجل قبل المتابعة.'),
 if(pending!=null&&!conflict)const Text('أعد إرسال نفس الرسالة للتحقق من نتيجة المحاولة السابقة.'),
 action(pending==null?'إرسال رسالة':'إعادة المحاولة',busy||conflict?null:send),
 ],
 ]),()=>Navigator.pop(context),subtitle:widget.api.role==AppRole.admin?'مراسلات جهة العمل لهذا الطلب':'مراسلات إدارة الربيع لهذا الطلب')));
}

/// Authorized staff inbox. The server's cursor is opaque and scoped to this list.
class StaffInboxPage extends StatefulWidget{
 final MobileApi api;const StaffInboxPage({super.key,required this.api});
 @override State<StaffInboxPage> createState()=>_StaffInboxPageState();
}
class _StaffInboxPageState extends State<StaffInboxPage>{
 List<Json> items=[];String? cursor,error;bool busy=false;
 @override void initState(){super.initState();load();}
 bool get permitted=>widget.api.hasPermission('ReviewStaffing');
 Future<void> load({bool more=false})async{
 if(busy||!permitted)return;setState((){busy=true;error=null;});
 try{
 final r=await widget.api.call('ReadIncomingMessages',query:{'limit':'20',if(more&&cursor!=null)'after':cursor}) as Json;
 if(mounted)setState((){
 if(!more)items=[];
 final seen=items.map((x)=>x['id']).toSet();
 items.addAll(records(r).where((x)=>seen.add(x['id'])));
 cursor=r['next'] as String?;
 });
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> open(Json m)async{
 if(busy||!permitted)return;
 setState(()=>busy=true);
 try{
 final request=await widget.api.call('ReadStaffStaffing',path:{'id':m['requestId']}) as Json;
 if(mounted)await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffingMessagesPage(api:widget.api,requestId:m['requestId'],readOnly:const ['Rejected','Cancelled'].contains(request['status']))));
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:employerFrame('staffMessages',ListView(padding:EdgeInsets.zero,children:[
 if(!permitted)const Text('لا تملك صلاحية الوصول'),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)Text(error!),
 if(permitted&&!busy&&items.isEmpty&&error==null)const Text('لا توجد رسائل واردة'),
 for(final m in items)Card(child:ListTile(title:Text(textValue(m['body'])),subtitle:Text(dateText(m['createdAt'])),onTap:busy?null:()=>open(m))),
 if(cursor!=null)TextButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 TextButton(onPressed:busy||!permitted?null:()=>load(),child:const Text('تحديث')),
 ]),()=>Navigator.pop(context),subtitle:'الرسائل الواردة من جهات العمل')));
}
