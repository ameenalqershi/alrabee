import 'package:flutter/material.dart';
import 'api.dart';
import 'account_review.dart';
import 'display.dart';
import 'figma_bindings.dart';
import 'readiness.dart' show permissionLabels;

/// "3 وظائف مفتوحة" with Arabic number agreement.
String openJobsText(dynamic v)=>switch(v){0=>'لا وظائف مفتوحة حاليًا',1=>'وظيفة مفتوحة واحدة',2=>'وظيفتان مفتوحتان',final int n when n<=10=>'$n وظائف مفتوحة',_=>'${textValue(v)} وظيفة مفتوحة'};
String? _filled(TextEditingController c)=>c.text.trim().isEmpty?null:c.text.trim();

/// Public directory of verified companies that asked to appear. Advertisements stay
/// confidential on their own page; only the company's own profile lists its openings.
class CompaniesPage extends StatefulWidget{
 final MobileApi api;final Future<void> Function(BuildContext context,String jobId) openJob;
 const CompaniesPage({super.key,required this.api,required this.openJob});
 @override State<CompaniesPage> createState()=>_CompaniesPageState();
}
class _CompaniesPageState extends State<CompaniesPage>{
 final search=TextEditingController(),city=TextEditingController();
 List<Json> items=[];String? next,error;bool busy=false;Map<String,dynamic> applied={};
 @override void initState(){super.initState();load();}
 @override void dispose(){search.dispose();city.dispose();super.dispose();}
 Future<void> load({bool more=false})async{
 if(busy||more&&next==null)return;
 if(!more)applied={if(_filled(search)!=null)'q':_filled(search),if(_filled(city)!=null)'city':_filled(city)};
 setState((){busy=true;error=null;if(!more){items=[];next=null;}});
 try{
 final x=await widget.api.call('ListPublicOrganizations',query:{...applied,'limit':'20',if(more)'after':next}) as Json;
 if(mounted)setState((){final seen=items.map((r)=>r['id']).toSet();items=[...items,...records(x).where((r)=>seen.add(r['id']))];next=x['next'] as String?;});
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:settingsFrame('privacy',title:'دليل الشركات',ListView(padding:EdgeInsets.zero,children:[
 TextField(controller:search,maxLength:100,textInputAction:TextInputAction.search,onSubmitted:(_)=>load(),decoration:const InputDecoration(labelText:'اسم الشركة أو القطاع')),
 TextField(controller:city,maxLength:120,onSubmitted:(_)=>load(),decoration:const InputDecoration(labelText:'المدينة')),
 action('بحث',busy?null:()=>load()),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)...[Text(error!),TextButton(onPressed:busy?null:()=>load(),child:const Text('إعادة المحاولة'))],
 if(!busy&&error==null&&items.isEmpty)const Padding(padding:EdgeInsets.all(12),child:Text('لا توجد شركات مطابقة.')),
 for(final c in items)Card(child:ListTile(leading:const Icon(Icons.business),title:Text(textValue(c['name'])),subtitle:Text([c['sector'],c['city'],openJobsText(c['openJobs'])].whereType<String>().join(' · ')),trailing:const Icon(Icons.chevron_right),
 onTap:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>CompanyPage(api:widget.api,id:c['id'] as String,openJob:widget.openJob))))),
 if(next!=null)OutlinedButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 ]),()=>Navigator.pop(context))));
}
class CompanyPage extends StatefulWidget{
 final MobileApi api;final String id;final Future<void> Function(BuildContext context,String jobId) openJob;
 const CompanyPage({super.key,required this.api,required this.id,required this.openJob});
 @override State<CompanyPage> createState()=>_CompanyPageState();
}
class _CompanyPageState extends State<CompanyPage>{
 Json? data;String? error;bool busy=false;
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy)return;setState((){busy=true;error=null;});
 try{final d=await widget.api.call('ReadPublicOrganization',path:{'id':widget.id}) as Json;if(d['organization'] is! Json||d['jobs'] is! List)throw const FormatException('Company');if(mounted)setState(()=>data=d);}
 catch(e){if(mounted)setState((){data=null;error=msg(e);});}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context){
 final o=data?['organization'] as Json?,jobs=data==null?const <Json>[]:records(data!['jobs']);
 return Scaffold(body:FigmaViewport(child:settingsFrame('privacy',title:textValue(o?['name']??'الشركة'),ListView(padding:EdgeInsets.zero,children:[
 if(busy)const LinearProgressIndicator(),
 if(error!=null)...[Text(error!),TextButton(onPressed:busy?null:load,child:const Text('إعادة المحاولة'))],
 if(o!=null)...[
 for(final f in const {'sector':'القطاع','city':'المدينة','website':'الموقع'}.entries)if(o[f.key]!=null)ListTile(title:Text(f.value),subtitle:f.key=='website'?SelectableText(ltr(o[f.key])):Text(textValue(o[f.key]))),
 if(data!['summary']!=null)ListTile(title:const Text('نبذة'),subtitle:Text(textValue(data!['summary']))),
 const Divider(),Text('الوظائف المفتوحة',style:const TextStyle(fontWeight:FontWeight.w700)),
 if(jobs.isEmpty)const Padding(padding:EdgeInsets.all(12),child:Text('لا توجد وظائف مفتوحة لدى هذه الشركة حاليًا.')),
 for(final j in jobs)Card(child:ListTile(title:Text(textValue(j['title'])),subtitle:Text([if((j['city']??'')!='')textValue(j['city']),label(j['employmentType']),if(j['workMode']!=null)label(j['workMode'])].join(' · ')),trailing:const Icon(Icons.chevron_right),onTap:()async{await widget.openJob(context,j['id'] as String);if(mounted)await load();})),
 ],
 ]),()=>Navigator.pop(context))));
 }
}

/// Registered candidates and employers, for staff holding ManageUsers.
class UsersPage extends StatefulWidget{
 final MobileApi api;const UsersPage({super.key,required this.api});
 @override State<UsersPage> createState()=>_UsersPageState();
}
class _UsersPageState extends State<UsersPage>{
 final search=TextEditingController();String kind='',state='';
 List<Json> items=[];String? next,error;bool busy=false;String? term;
 bool get allowed=>accountReviewAllowed(widget.api,'ManageUsers');
 @override void initState(){super.initState();load();}
 @override void dispose(){search.dispose();super.dispose();}
 Future<void> load({bool more=false})async{
 if(!allowed||busy||more&&next==null)return;
 if(!more)term=_filled(search);
 setState((){busy=true;error=null;if(!more){items=[];next=null;}});
 try{
 final x=await widget.api.call('ListStaffDirectoryAccounts',query:{if(term!=null)'q':term,if(kind!='')'kind':kind,if(state!='')'state':state,'limit':'20',if(more)'after':next}) as Json;
 if(mounted)setState((){final seen=items.map((r)=>r['userId']).toSet();items=[...items,...records(x).where((r)=>seen.add(r['userId']))];next=x['next'] as String?;});
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:accountReviewFrame('accountLookup',ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية إدارة الحسابات')else...[
 TextField(controller:search,maxLength:100,textInputAction:TextInputAction.search,onSubmitted:(_)=>load(),decoration:const InputDecoration(labelText:'الاسم أو البريد')),
 DropdownButtonFormField<String>(initialValue:kind,decoration:const InputDecoration(labelText:'نوع الحساب'),items:[for(final k in const ['','Candidate','Employer'])DropdownMenuItem(value:k,child:Text(k==''?'كل الأنواع':accountKind(k)))],onChanged:busy?null:(v){setState(()=>kind=v!);load();}),
 DropdownButtonFormField<String>(initialValue:state,decoration:const InputDecoration(labelText:'الحالة'),items:[for(final s in const {'':'كل الحالات','Active':'نشط','Suspended':'موقوف','Unconfirmed':'غير مؤكد'}.entries)DropdownMenuItem(value:s.key,child:Text(s.value))],onChanged:busy?null:(v){setState(()=>state=v!);load();}),
 action('بحث',busy?null:()=>load()),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)...[Text(error!),TextButton(onPressed:busy?null:()=>load(),child:const Text('إعادة المحاولة'))],
 if(!busy&&error==null&&items.isEmpty)const Padding(padding:EdgeInsets.all(12),child:Text('لا توجد حسابات مطابقة.')),
 for(final u in items)Card(child:ListTile(title:Text(textValue(u['displayName'])),subtitle:Text('${ltr(u['email'])}\n${accountKind(u['kind'])} · ${accountState(u)}'),isThreeLine:true,trailing:const Icon(Icons.chevron_right),
 onTap:()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>AccountDetailPage(api:widget.api,userId:u['userId'] as String)));if(mounted)await load();})),
 if(next!=null)OutlinedButton(onPressed:busy?null:()=>load(more:true),child:const Text('عرض المزيد')),
 ],
 ]),()=>Navigator.pop(context))));
}

/// Staff members with the permissions each one holds, for staff holding ManageStaff.
class StaffMembersPage extends StatefulWidget{
 final MobileApi api;const StaffMembersPage({super.key,required this.api});
 @override State<StaffMembersPage> createState()=>_StaffMembersPageState();
}
class _StaffMembersPageState extends State<StaffMembersPage>{
 List<Json> items=[];String? error;bool busy=false;
 bool get allowed=>accountReviewAllowed(widget.api,'ManageStaff');
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(!allowed||busy)return;setState((){busy=true;error=null;});
 try{final x=records(await widget.api.call('ListStaffMembers'));if(mounted)setState(()=>items=x);}
 catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:readinessFrame('permissions',title:'المشرفون والصلاحيات',ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 const Text('إضافة موظف جديد تتم خارج التطبيق بواسطة مشغّل مخوّل؛ لا تُدخل بيانات اعتماد أو رموز تحقق هنا.'),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)...[Text(error!),TextButton(onPressed:busy?null:load,child:const Text('إعادة المحاولة'))],
 for(final m in items)Card(child:ListTile(title:Text(textValue(m['displayName'])),subtitle:Text('${ltr(m['email'])}\n${m['enabled']==true?'مفعّل':'معطّل'} · الصلاحيات: ${(m['permissions'] as List).length}${m['userId']==widget.api.userId?' · حسابك':''}'),isThreeLine:true,trailing:const Icon(Icons.chevron_right),
 onTap:()async{await Navigator.push(context,MaterialPageRoute(builder:(_)=>StaffMemberPage(api:widget.api,member:m)));if(mounted)await load();})),
 ],
 ]),()=>Navigator.pop(context))));
}
class StaffMemberPage extends StatefulWidget{
 final MobileApi api;final Json member;const StaffMemberPage({super.key,required this.api,required this.member});
 @override State<StaffMemberPage> createState()=>_StaffMemberPageState();
}
class _StaffMemberPageState extends State<StaffMemberPage>{
 late final Set<String> granted=(widget.member['permissions'] as List).cast<String>().toSet();
 late Set<String> chosen={...granted};bool busy=false;String? error;
 String get id=>widget.member['userId'] as String;
 // The server refuses self-administration, so the controls are not offered either.
 bool get editable=>accountReviewAllowed(widget.api,'ManageStaff')&&id!=widget.api.userId&&widget.member['enabled']==true;
 bool get changed=>chosen.length!=granted.length||!chosen.containsAll(granted);
 Future<void> run({required bool disable})async{
 if(!editable||busy)return;
 final name=textValue(widget.member['displayName']);
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:Text(disable?'تعطيل $name؟':'حفظ صلاحيات $name؟'),content:Text(disable?'سيتوقف دخول هذا الموظف فورًا وتنتهي جلساته.':'ستنتهي جلسات هذا الموظف المفتوحة، وتسري الصلاحيات الجديدة عند دخوله التالي.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('تأكيد'))]));
 if(yes!=true||!mounted)return;
 setState((){busy=true;error=null;});
 try{
 await widget.api.call(disable?'DisableStaffAccount':'ReplaceStaffPermissions',path:{'userId':id},body:disable?null:{'permissions':[for(final p in permissionLabels.keys)if(chosen.contains(p))p]});
 if(mounted)Navigator.pop(context,true);
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:readinessFrame('permissions',title:textValue(widget.member['displayName']),ListView(padding:EdgeInsets.zero,children:[
 ListTile(title:Text(ltr(widget.member['email'])),subtitle:Text('${widget.member['enabled']==true?'مفعّل':'معطّل'} · آخر دخول: ${widget.member['lastSignInAt']==null?'لم يدخل بعد':dateText(widget.member['lastSignInAt'])}')),
 if(id==widget.api.userId)const Text('هذا حسابك. يعدّل صلاحياتك مشرف آخر.'),
 for(final p in permissionLabels.entries)CheckboxListTile(dense:true,title:Text(p.value),value:chosen.contains(p.key),onChanged:!editable||busy?null:(v)=>setState(()=>v==true?chosen.add(p.key):chosen.remove(p.key))),
 if(error!=null)Text(error!),
 if(editable)...[
 action('حفظ الصلاحيات',busy||!changed?null:()=>run(disable:false)),
 action('تعطيل الموظف',busy?null:()=>run(disable:true),secondary:true),
 ],
 ]),()=>Navigator.pop(context))));
}
