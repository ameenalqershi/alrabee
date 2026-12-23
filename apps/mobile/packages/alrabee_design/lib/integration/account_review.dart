import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'settings.dart' show validReceiptId,receiptStatus;

bool accountReviewAllowed(MobileApi api,String permission)=>api.role==AppRole.admin&&api.signedIn&&api.hasPermission(permission);
bool accountLookupId(String value)=>validReceiptId(value)&&value!='00000000-0000-0000-0000-000000000000';
Json reviewPayload(Json current,{required bool privacy,required bool choice,required String reason}){
 final revision=current['revision'],r=reason.trim();
 if(revision is! int||revision<0||r.isEmpty||r.length>2000||r.runes.any((c)=>(c<32&&![9,10,13].contains(c))||(c>=127&&c<=159)||c==0xad||c==0x61c||(c>=0x200b&&c<=0x200f)||(c>=0x202a&&c<=0x202e)||(c>=0x2060&&c<=0x206f)||c==0xfeff))throw const FormatException('Reason');
 if(privacy&&current['status']!='Pending'||!privacy&&(current['suspended'] is! bool||current['suspended']==choice))throw const FormatException('State');
 return {'revision':revision,privacy?'approve':'suspended':choice,'reason':r};
}
class AccountLookupPage extends StatefulWidget{
 final MobileApi api;
 const AccountLookupPage({super.key,required this.api});
 @override State<AccountLookupPage> createState()=>_AccountLookupPageState();
}
class _AccountLookupPageState extends State<AccountLookupPage>{
 final id=TextEditingController();
 String? error;
 @override void dispose(){id.dispose();super.dispose();}
 bool get allowed=>accountReviewAllowed(widget.api,'ManageUsers');
 Future<void> open()async{
 if(!allowed)return;
 final target=id.text.trim();
 if(!accountLookupId(target)){setState(()=>error='أدخل معرّف الحساب الكامل (UUID)');return;}
 setState(()=>error=null);
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>AccountDetailPage(api:widget.api,userId:target)));
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:accountReviewFrame('accountLookup',ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية إدارة الحسابات')else...[
 const Text('استعراض حساب محدد بمعرفه الموثق. لا يوفر العقد دليلًا عامًا للمستخدمين أو بحثًا بالاسم.'),
 TextField(controller:id,maxLength:36,decoration:const InputDecoration(labelText:'معرّف الحساب UUID')),
 if(error!=null)Text(error!),
 action('عرض الحساب',open),
 ],
 ]),()=>Navigator.pop(context))));
}
class AccountDetailPage extends StatefulWidget{
 final MobileApi api;final String userId;
 const AccountDetailPage({super.key,required this.api,required this.userId});
 @override State<AccountDetailPage> createState()=>_AccountDetailPageState();
}
class _AccountDetailPageState extends State<AccountDetailPage>{
 Json? current;List<Json> history=[];String? error,historyError;bool busy=false;
 bool get allowed=>accountReviewAllowed(widget.api,'ManageUsers');
 bool get canReadHistory=>allowed&&widget.api.hasPermission('ReadAudit');
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy||!allowed||!accountLookupId(widget.userId))return;
 setState((){busy=true;current=null;history=[];error=null;historyError=null;});
 try{
 final d=await widget.api.call('ReadAccountModeration',path:{'id':widget.userId}) as Json;
 if(d['userId']!=widget.userId||d['suspended'] is! bool||d['revision'] is! int)throw const FormatException('Account');
 if(mounted)setState(()=>current=d);
 if(canReadHistory){try{final rows=records(await widget.api.call('ReadAccountHistory',path:{'id':widget.userId}));if(mounted)setState(()=>history=rows);}catch(e){if(mounted)setState(()=>historyError=msg(e));}}
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> decide()async{
 final d=current;if(d==null||busy||!allowed)return;
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>ReviewDecisionPage(api:widget.api,id:widget.userId,snapshot:d,privacy:false,choice:d['suspended']!=true)));
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:accountReviewFrame('accountDetail',ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول'),
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(allowed&&current!=null)...[
 ListTile(title:const Text('معرّف الحساب'),subtitle:Text(textValue(current!['userId']))),
 ListTile(title:const Text('نوع الحساب'),subtitle:Text(textValue(current!['kind']))),
 ListTile(title:const Text('الحالة'),subtitle:Text(current!['suspended']==true?'معلق':'غير معلق')),
 if(canReadHistory)...[
 const Text('سجل القرارات'),if(historyError!=null)Text(historyError!),
 for(final h in history)Card(child:ListTile(title:Text(textValue(h['action'])),subtitle:Text(textValue(h['reason'])))),
 ],
 action(current!['suspended']==true?'استعادة الحساب':'تعليق الحساب',busy?null:decide),
 ],
 TextButton(onPressed:busy||!allowed?null:load,child:const Text('تحديث')),
 ]),()=>Navigator.pop(context))));
}
class PrivacyReviewPage extends StatelessWidget{
 final MobileApi api;final Json row;
 const PrivacyReviewPage({super.key,required this.api,required this.row});
 @override Widget build(BuildContext context){
 final request=row['request'] as Json;
 final permitted=accountReviewAllowed(api,'ManagePrivacy');
 return Scaffold(body:FigmaViewport(child:accountReviewFrame('privacyDecision',ListView(padding:EdgeInsets.zero,children:[
 if(!permitted)const Text('لا تملك صلاحية الوصول')else...[
 ListTile(title:const Text('معرّف طلب المحو'),subtitle:Text(textValue(request['id']))),
 ListTile(title:const Text('معرّف الحساب'),subtitle:Text(textValue(row['userId']))),
 ListTile(title:const Text('الحالة'),subtitle:Text(receiptStatus(request['status']))),
 const Text('الموافقة تعني محو البيانات المحددة وإلغاء الجلسات؛ تبقى الأدلة المرتبطة بالطلبات مقيدة وفق سياسة الاحتفاظ. يجب مراجعة الطلب والتحقق من الإجراءات المعتمدة قبل اتخاذ القرار.'),
 if(request['status']=='Pending')for(final choice in [true,false])action(choice?'مراجعة الموافقة على المحو':'مراجعة رفض الطلب',()async{
 await Navigator.push(context,MaterialPageRoute(builder:(_)=>ReviewDecisionPage(api:api,id:request['id'],snapshot:request,privacy:true,choice:choice)));
 if(context.mounted)Navigator.pop(context);
 }),
 ],
 ]),()=>Navigator.pop(context))));
 }
}
class ReviewDecisionPage extends StatefulWidget{
 final MobileApi api;final String id;final Json snapshot;final bool privacy,choice;
 const ReviewDecisionPage({super.key,required this.api,required this.id,required this.snapshot,required this.privacy,required this.choice});
 @override State<ReviewDecisionPage> createState()=>_ReviewDecisionPageState();
}
class _ReviewDecisionPageState extends State<ReviewDecisionPage>{
 final reason=TextEditingController();bool busy=false,stale=false;String? error;
 bool get allowed=>accountReviewAllowed(widget.api,widget.privacy?'ManagePrivacy':'ManageUsers');
 String get title=>widget.privacy?(widget.choice?'اعتماد المحو المقيد':'رفض طلب المحو'):(widget.choice?'تعليق الحساب':'استعادة الحساب');
 @override void dispose(){reason.dispose();super.dispose();}
 Future<void> save()async{
 if(!allowed||busy||stale||!accountLookupId(widget.id))return;
 Json body;
 try{body=reviewPayload(widget.snapshot,privacy:widget.privacy,choice:widget.choice,reason:reason.text);}catch(_){setState(()=>error='تحقق من الحالة ومبرر القرار (حتى 2000 حرف)');return;}
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:Text('تأكيد $title'),content:Text(widget.privacy&&widget.choice?'هذا الإجراء يمحو بيانات محددة ويوقف الوصول للحساب. تحقق من الطلب قبل التأكيد.':'سيُسجّل القرار ومبرره في السجل الإداري.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('تأكيد القرار'))]));
 if(yes!=true||!mounted||busy||!allowed)return;
 setState((){busy=true;error=null;});
 try{
 final result=await widget.api.call(widget.privacy?'DecideErasure':'ChangeAccountModeration',path:{'id':widget.id},body:body) as Json;
 if(result[widget.privacy?'id':'userId']!=widget.id)throw const FormatException('Receipt');
 if(mounted)Navigator.pop(context,true);
 }catch(e){if(mounted)setState((){error=msg(e);stale=e is! ApiFailure||e.status==409||e.status==0||e.status>=500;});}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:accountReviewFrame(widget.privacy?'privacyDecision':'accountDecision',ListView(padding:EdgeInsets.zero,children:[
 Text(title),if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 TextField(controller:reason,maxLength:2000,maxLines:4,enabled:!busy&&!stale,decoration:const InputDecoration(labelText:'مبرر القرار')),
 if(error!=null)Text(error!),
 action(stale?'عودة لتحميل أحدث نسخة':'مراجعة القرار',busy?null:stale?()=>Navigator.pop(context):save),
 ],
 ]),()=>Navigator.pop(context))));
}
