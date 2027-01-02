import 'dart:convert';
import 'dart:typed_data';
import 'documents.dart';
import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'employer.dart' show messageUuid;

const reportCategories={'Misleading':'معلومات مضللة','Fraud':'احتيال','Inappropriate':'محتوى غير مناسب','Other':'سبب آخر'};
Json reportPayload(String id,String category,String description){
 final d=description.trim();
 if(!reportCategories.containsKey(category)||d.isEmpty||d.length>2000||d.runes.any((r)=>(r<32&&![9,10,13].contains(r))||(r>=127&&r<=159)))throw const FormatException('Report');
 return {'reportId':id,'category':category,'description':d};
}
bool validReceiptId(String id)=>RegExp(r'^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$').hasMatch(id);
String receiptStatus(dynamic s)=>const {'Submitted':'مُرسل','Pending':'قيد المراجعة','Review':'قيد المراجعة','Resolved':'تمت المعالجة','Dismissed':'مرفوض','Approved':'معتمد','Rejected':'مرفوض','RestrictedErasure':'تم تنفيذ الحذف'}[s]??textValue(s);

class NotificationPreferencesPage extends StatefulWidget{
 final MobileApi api;
 const NotificationPreferencesPage({super.key,required this.api});
 @override State<NotificationPreferencesPage> createState()=>_NotificationPreferencesPageState();
}
class _NotificationPreferencesPageState extends State<NotificationPreferencesPage>{
 bool? value;bool busy=false;String? error,notice;
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy)return;setState((){busy=true;error=null;notice=null;value=null;});
 try{final r=await widget.api.call('ReadNotificationPreferences') as Json;if(r['applicationStatusUpdates'] is! bool)throw const FormatException('Preference');if(mounted)setState(()=>value=r['applicationStatusUpdates']);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> save()async{
 if(busy||value==null)return;setState((){busy=true;error=null;notice=null;});
 try{await widget.api.call('SaveNotificationPreferences',body:{'applicationStatusUpdates':value});if(mounted)setState(()=>notice='تم حفظ التفضيلات');}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:settingsFrame('preferences',ListView(padding:EdgeInsets.zero,children:[
 if(busy)const LinearProgressIndicator(),
 if(value!=null)...[SwitchListTile(title:const Text('تحديثات حالة الطلبات'),value:value!,onChanged:busy?null:(v)=>setState((){value=v;notice=null;})),action('حفظ التفضيلات',busy?null:save)],
 if(error!=null)Text(error!),if(notice!=null)Text(notice!),
 TextButton(onPressed:busy?null:load,child:const Text('إعادة تحميل التفضيلات')),
 ]),()=>Navigator.pop(context))));
}
class JobReportPage extends StatefulWidget{
 final MobileApi api;final String jobId;
 const JobReportPage({super.key,required this.api,required this.jobId});
 @override State<JobReportPage> createState()=>_JobReportPageState();
}
class _JobReportPageState extends State<JobReportPage>{
 final description=TextEditingController();
 String category='Misleading';Json? pending,receipt;String? error;bool busy=false,conflict=false;
 @override void dispose(){description.dispose();super.dispose();}
 Future<void> send()async{
 if(busy||conflict||receipt!=null)return;
 try{pending??=reportPayload(messageUuid(),category,description.text);}
 catch(_){setState(()=>error='أدخل سبب البلاغ (حتى 2000 حرف).');return;}
 setState((){busy=true;error=null;});
 try{final r=await widget.api.call('SubmitJobReport',path:{'job':widget.jobId},body:pending) as Json;if(r['id']!=pending!['reportId']||r['jobId']!=widget.jobId)throw const FormatException('Report receipt');if(mounted)setState(()=>receipt=r);}
 catch(e){if(mounted)setState((){error=msg(e);if(e is ApiFailure&&e.status==400)pending=null;if(e is ApiFailure&&e.status==409)conflict=true;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> check()async{
 if(busy||pending==null)return;setState(()=>busy=true);
 try{final r=await widget.api.call('ReadOwnReport',path:{'id':pending!['reportId']}) as Json;if(r['id']!=pending!['reportId']||r['jobId']!=widget.jobId)throw const FormatException('Receipt');if(mounted)setState((){receipt=r;error=null;});}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:settingsFrame('report',ListView(padding:EdgeInsets.zero,children:[
 if(receipt!=null)...[const Text('تم استلام البلاغ'),SelectableText(textValue(receipt!['id'])),Text(receiptStatus(receipt!['status'])),TextButton(onPressed:busy?null:check,child:const Text('تحديث حالة البلاغ'))]
 else...[
 DropdownButtonFormField<String>(initialValue:category,items:reportCategories.entries.map((e)=>DropdownMenuItem(value:e.key,child:Text(e.value))).toList(),onChanged:busy||pending!=null?null:(v)=>setState(()=>category=v!),decoration:const InputDecoration(labelText:'نوع المخالفة')),
 TextField(controller:description,maxLength:2000,maxLines:5,enabled:!busy&&pending==null,decoration:const InputDecoration(labelText:'تفاصيل البلاغ')),
 action(pending==null?'إرسال البلاغ':'إعادة إرسال البلاغ نفسه',busy||conflict?null:send),
 if(pending!=null)TextButton(onPressed:busy?null:check,child:const Text('تحقق من البلاغ السابق')),
 ],
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 ]),()=>Navigator.pop(context))));
}

class PrivacyPage extends StatefulWidget{
 final MobileApi api;
 const PrivacyPage({super.key,required this.api});
 @override State<PrivacyPage> createState()=>_PrivacyPageState();
}
class _PrivacyPageState extends State<PrivacyPage>{
 final lookup=TextEditingController();String? pending,error;Json? receipt;bool busy=false,conflict=false;
 @override void dispose(){lookup.dispose();super.dispose();}
 Future<void> request()async{
 if(busy||conflict||receipt!=null&&receipt!['status']!='Rejected')return;
 // A refused request is finished; asking again is a new request with its own number.
 if(receipt!=null)pending=null;
 if(pending==null){
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:const Text('طلب محو الحساب؟'),content:const Text('هذا طلب مراجعة للإدارة، وليس حذفًا فوريًا. عند الموافقة تُمحى بيانات الحساب المحددة وتُلغى الجلسات، وقد تبقى سجلات الطلبات والمستندات المرتبطة بها وأدلة التدقيق مقيدة وفق سياسة الاحتفاظ.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('إرسال طلب المراجعة'))]));
 if(yes!=true||!mounted)return;pending=messageUuid();
 }
 setState((){busy=true;error=null;});
 try{final r=await widget.api.call('RequestErasure',body:{'requestId':pending}) as Json;if(r['id']!=pending)throw const FormatException('Erasure receipt');if(mounted)setState((){receipt=r;lookup.text=r['id'];});}
 catch(e){if(mounted)setState((){error=msg(e);lookup.text=pending??'';if(e is ApiFailure&&e.status==400)pending=null;if(e is ApiFailure&&e.status==409)conflict=true;});}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> check()async{
 if(busy)return;final id=lookup.text.trim();if(!validReceiptId(id)){setState(()=>error='أدخل رقم الطلب الصحيح');return;}
 setState((){busy=true;error=null;});
 try{final r=await widget.api.call('ReadErasure',path:{'id':id}) as Json;if(r['id']!=id)throw const FormatException('Receipt');if(mounted)setState(()=>receipt=r);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> export()async{
 if(busy)return;setState((){busy=true;error=null;});
 try{final r=await widget.api.call('ExportPersonalData');if(r is! Json)throw const FormatException('Export');if(mounted)await Navigator.push(context,MaterialPageRoute(builder:(_)=>_ExportPreview(data:r,api:widget.api)));}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:settingsFrame('privacy',ListView(padding:EdgeInsets.zero,children:[
 const Text('بياناتك المهنية ليست دليلًا عامًا للشركات. تخضع عمليات الوصول للصلاحيات وسياسة السرية.'),
 action('عرض نسخة بياناتي',busy?null:export),
 const Text('طلب محو الحساب يخضع لمراجعة الإدارة؛ قد تبقى سجلات مرتبطة بالطلبات وفق سياسة الاحتفاظ.'),
 if(receipt==null||receipt!['status']=='Rejected')action(pending==null?'طلب محو الحساب':'إعادة إرسال الطلب نفسه',busy||conflict?null:request,secondary:true),
 if(receipt!=null)...[SelectableText(textValue(receipt!['id'])),Text(receiptStatus(receipt!['status']))],
 TextField(controller:lookup,enabled:!busy,decoration:const InputDecoration(labelText:'رقم طلب المحو')),
 TextButton(onPressed:busy?null:check,child:const Text('متابعة حالة الطلب')),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 ]),()=>Navigator.pop(context))));
}
class _ExportPreview extends StatefulWidget{
 final Json data;final MobileApi api;
 const _ExportPreview({required this.data,required this.api});
 @override State<_ExportPreview> createState()=>_ExportPreviewState();
}
class _ExportPreviewState extends State<_ExportPreview>{
 bool busy=false;String? notice;
 Future<void> save()async{
 if(busy||!widget.api.signedIn)return;
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:const Text('حفظ بياناتك الشخصية؟'),content:const Text('قد يحتوي الملف على بيانات شخصية. اختر مكانًا آمنًا، فالنسخة الخارجية لا تخضع لحماية الوصول داخل التطبيق.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('اختيار مكان الحفظ'))]));
 if(yes!=true||!mounted||!widget.api.signedIn)return;
 setState((){busy=true;notice=null;});
 try{final bytes=Uint8List.fromList(utf8.encode(const JsonEncoder.withIndent('  ').convert(widget.data)));try{if(await savePersonalFile(widget.api,bytes,pdf:false)&&mounted)setState(()=>notice='تم حفظ نسخة البيانات');}finally{bytes.fillRange(0,bytes.length,0);}}
 catch(e){if(mounted)setState(()=>notice=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(appBar:AppBar(title:const Text('نسخة البيانات الخاصة')),body:ListView(padding:const EdgeInsets.all(16),children:[
 const Text('هذه معاينة خاصة داخل التطبيق. لا تُحفظ نسخة على الجهاز تلقائيًا.'),
 if(documentNativeAvailable&&widget.api.signedIn)FilledButton(onPressed:busy?null:save,child:const Text('حفظ نسخة JSON')),
 if(notice!=null)Text(notice!),
 const SizedBox(height:12),if(widget.api.signedIn)Text(const JsonEncoder.withIndent('  ').convert(widget.data),textDirection:TextDirection.ltr),
 ]));
}

class SessionsPage extends StatefulWidget{
 final MobileApi api;const SessionsPage({super.key,required this.api});
 @override State<SessionsPage> createState()=>_SessionsPageState();
}
class _SessionsPageState extends State<SessionsPage>{
 Json? current;List<Json> items=[];String? error;bool busy=false;
 bool get staff=>widget.api.role==AppRole.admin;
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy)return;setState((){busy=true;error=null;current=null;items=[];});
 try{final c=await widget.api.call(staff?'GetCurrentStaffSession':'GetCurrentPublicSession') as Json;
 final rows=staff?<Json>[c]:records(await widget.api.call('ListPublicSessions'));
 if(mounted)setState((){current=c;items=rows;});}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> revoke({String? id,bool all=false})async{
 if(busy||staff||current==null)return;
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:Text(all?'إنهاء جميع الجلسات؟':'إنهاء الجلسة؟'),content:Text(all?'سيتم تسجيل خروجك أيضًا من الجهاز الحالي.':'ستحتاج هذه الجلسة إلى تسجيل الدخول مرة أخرى.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('تأكيد'))]));
 if(yes!=true||!mounted)return;setState(()=>busy=true);
 try{
 await widget.api.call(all?'LogoutAllPublicSessions':'RevokePublicSession',path:all?{}:{'sessionId':id!});
 if(all||id==current!['sessionId']){widget.api.clearSession();if(mounted)Navigator.pop(context);return;}
 }catch(e){if(mounted)setState(()=>error=msg(e));return;}finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:settingsFrame('sessions',ListView(padding:EdgeInsets.zero,children:[
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 for(final row in items)Card(child:ListTile(title:Text(row['sessionId']==current?['sessionId']?'الجلسة الحالية':'جلسة أخرى'),subtitle:Text('تنتهي: ${dateText(row['expiresAt'])}'),trailing:staff?null:TextButton(onPressed:busy?null:()=>revoke(id:row['sessionId']),child:const Text('إنهاء')))),
 if(!staff&&current!=null)action('إنهاء جميع الجلسات بما فيها الحالية',busy?null:()=>revoke(all:true),secondary:true),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث')),
 ]),()=>Navigator.pop(context))));
}
