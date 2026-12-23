import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';

const permissionLabels={
 'ReviewStaffing':'مراجعة الاحتياجات','PrepareJob':'إعداد الإعلانات','PublishJob':'نشر الإعلانات','EditJob':'تعديل الإعلانات','CloseJob':'إغلاق الإعلانات','ManageApplications':'إدارة الطلبات','ReadCandidateDocuments':'قراءة مستندات المرشحين','CoordinateInterviews':'تنسيق المقابلات','ReviewOrganizations':'مراجعة الجهات','ManageUsers':'إدارة الحسابات','ReviewReports':'مراجعة البلاغات','ReadAudit':'قراءة التدقيق','ManageStaff':'إدارة المشرفين','ManagePrivacy':'إدارة الخصوصية',
};
bool readinessAllowed(MobileApi api,String kind)=>switch(kind){
 'permissions'||'platform'=>api.role==AppRole.admin&&api.signedIn,
 'staffEnrollment'=>api.role==AppRole.admin&&api.signedIn&&api.hasPermission('ManageStaff'),
 'privacyInfo'||'help'=>true,
 _=>false,
};
List<String> currentGrants(Json data){
 final value=data['permissions'];
 if(value is! List||value.any((v)=>v is! String||!permissionLabels.containsKey(v)))throw const FormatException('Permissions');
 return value.cast<String>().toSet().toList(growable:false);
}
class ReadinessPage extends StatefulWidget{
 final MobileApi api;final String kind;
 const ReadinessPage({super.key,required this.api,required this.kind});
 @override State<ReadinessPage> createState()=>_ReadinessPageState();
}
class _ReadinessPageState extends State<ReadinessPage>{
 Json? data;List<String>? grants;String? error;bool busy=false;
 final search=TextEditingController();
 bool get allowed=>readinessAllowed(widget.api,widget.kind);
 bool get remote=>['permissions','platform'].contains(widget.kind);
 @override void initState(){super.initState();if(remote)load();}
 @override void dispose(){search.dispose();super.dispose();}
 Future<void> load()async{
 if(!allowed||busy||!remote)return;
 setState((){busy=true;error=null;data=null;grants=null;});
 try{
 final d=await widget.api.call(widget.kind=='permissions'?'GetCurrentStaffSession':'GetServiceInfo') as Json;
 final g=widget.kind=='permissions'?currentGrants(d):null;
 if(g==null&&['name','version','utcTime'].any((k)=>d[k] is! String))throw const FormatException('Service');
 if(mounted)setState((){data=d;grants=g;});
 }catch(e){if(mounted)setState(()=>error=msg(e));}finally{if(mounted)setState(()=>busy=false);}
 }
 List<(String,String)> get articles=>[
 if(widget.api.role==AppRole.candidate)...[
 ('كيف أستكشف الوظائف؟','افتح قسم الوظائف واستخدم البحث والمرشحات. هوية جهة العمل سرية وفق سياسة المنصة.'),
 ('كيف أقدّم على وظيفة؟','سجّل الدخول، واختر وظيفة متاحة وسيرة ذاتية اجتازت الفحص، ثم وافق على مشاركة السيرة مع إدارة الربيع.'),
 ('كيف أتابع طلبي؟','افتح قسم الطلبات واعرض الحالة والمقابلات المتاحة.'),
 ],
 if(widget.api.role==AppRole.employer)...[
 ('كيف أرسل احتياجًا؟','سجّل الدخول، واختر جهة عملك من الجهات المتاحة، ثم أرسل تفاصيل الاحتياج للمراجعة. إرسال الاحتياج ليس نشرًا للإعلان.'),
 ('كيف أتابع الاحتياج؟','افتح الطلب واستخدم المراسلات مع الإدارة أو استكمل المعلومات المطلوبة.'),
 ],
 if(widget.api.role!=AppRole.admin)...[
 ('كيف أستعيد كلمة المرور؟','استخدم استعادة كلمة المرور من قسم حسابي، واتبع خطوات التحقق التي يتيحها التطبيق.'),
 ('كيف أراجع بياناتي؟','من حسابي اختر الخصوصية وبياناتي لعرض النسخة المتاحة أو تقديم طلب محو مقيد.'),
 ]else...[
 ('كيف أراجع صلاحياتي؟','افتح الأدوار والصلاحيات لعرض صلاحيات الجلسة الحالية. إنشاء المشرفين يتم وفق إجراء تشغيل معتمد خارج التطبيق.'),
 ('ماذا أفعل عند انتهاء الجلسة؟','سجّل الدخول مجددًا باستخدام بيانات حساب الإدارة والتحقق الثنائي.'),
 ],
 ('كيف أتواصل مع الدعم؟','لم تُعتمد قناة دعم رسمية داخل التطبيق بعد؛ لا يرسل هذا المركز طلبات دعم.'),
 ];
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:readinessFrame(widget.kind,ListView(padding:EdgeInsets.zero,children:[
 if(!allowed)const Text('لا تملك صلاحية الوصول')else...[
 if(busy)const LinearProgressIndicator(),if(error!=null)Text(error!),
 if(widget.kind=='permissions')...[
 const Text('صلاحيات جلستك الحالية فقط؛ لا يمثل هذا العرض قائمة المشرفين أو مصفوفة أدوار قابلة للتعديل.'),
 if(grants!=null)...[
 if(grants!.isEmpty)const Text('لا توجد صلاحيات ممنوحة لهذه الجلسة'),
 for(final g in grants!)ListTile(title:Text(permissionLabels[g]!),subtitle:Text(g),leading:const Icon(Icons.check_circle_outline)),
 ],
 if(widget.api.hasPermission('ManageStaff'))action('آلية إدارة المشرفين',()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>ReadinessPage(api:widget.api,kind:'staffEnrollment')))),
 ],
 if(widget.kind=='staffEnrollment')...[
 const Text('إضافة المشرفين تتم خارج التطبيق بواسطة مشغّل مخوّل وفق السياسة الحالية.'),
 const Text('لا يتيح العقد جلب صلاحيات المشرف المستهدف للتحقق منها. لذلك لم تُفعّل واجهة استبدال صلاحياته دون عرضها أولًا.'),
 const Text('لا تُدخل بيانات اعتماد أو رموز تحقق هنا.'),
 ],
 if(widget.kind=='platform')...[
 const Text('معلومات الخدمة للقراءة فقط. لا يوفر العقد الحالي عملية لتعديل إعدادات المنصة.'),
 if(data!=null)for(final f in const {'name':'اسم الخدمة','version':'الإصدار','utcTime':'وقت الخادم'}.entries)ListTile(title:Text(f.value),subtitle:Text(f.key=='utcTime'?dateText(data![f.key]):textValue(data![f.key]))),
 ],
 if(widget.kind=='privacyInfo')...[
 const Text('ملخص وظيفي مؤقت — ليس نص الشروط أو سياسة الخصوصية القانونية المعتمدة.',style:TextStyle(fontWeight:FontWeight.bold)),
 const Text('تُستخدم بيانات الحساب والطلبات والمستندات لمعالجة العمليات التي يدعمها النظام. الوصول مقيد بالدور والصلاحيات.'),
 const Text('الموافقة على طلب المحو تعني محوًا مقيدًا للبيانات المحددة، وقد تبقى السجلات والأدلة المرتبطة بالطلبات وفق السياسة المعتمدة.'),
 const Text('النص القانوني النهائي ومدد الاحتفاظ وقناة الدعم تحتاج إلى اعتماد قبل النشر. لا توجد موافقة قانونية تُجمع من هذه الشاشة.'),
 ],
 if(widget.kind=='help')...[
 const Text('إرشادات استخدام محلية، وليست خدمة مراسلة مع الدعم.'),
 TextField(controller:search,onChanged:(_)=>setState((){}),decoration:const InputDecoration(labelText:'ابحث في الإرشادات')),
 for(final article in articles.where((a)=>a.$1.contains(search.text.trim())||a.$2.contains(search.text.trim())))ExpansionTile(title:Text(article.$1),children:[Padding(padding:const EdgeInsets.all(12),child:Text(article.$2))]),
 if(!articles.any((a)=>a.$1.contains(search.text.trim())||a.$2.contains(search.text.trim())))const Text('لا توجد نتائج'),
 ],
 if(remote)TextButton(onPressed:busy?null:load,child:const Text('تحديث')),
 ],
 ]),()=>Navigator.pop(context))));
}
