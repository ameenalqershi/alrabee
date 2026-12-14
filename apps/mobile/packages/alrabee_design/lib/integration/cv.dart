import 'package:file_selector/file_selector.dart';
import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'documents.dart';
import 'figma_bindings.dart';

const maxPdfBytes=5*1024*1024;
typedef PickPdf=Future<XFile?> Function();
Future<XFile?> pickDevicePdf()=>openFile(acceptedTypeGroups:const [XTypeGroup(label:'PDF',extensions:['pdf'],mimeTypes:['application/pdf'],uniformTypeIdentifiers:['com.adobe.pdf'])]);
class CvFileFailure implements Exception{
 final String message;
 const CvFileFailure(this.message);
}
Future<Json?> uploadPickedCv(MobileApi api,PickPdf picker,{String? replaceId})async{
 if(api.role!=AppRole.candidate)throw const ApiFailure(403);
 final f=await picker();
 if(f==null)return null;
 final name=f.name;
 if(name.isEmpty||name.length>120||!name.toLowerCase().endsWith('.pdf')||name.contains('/')||name.contains('\\')||name.runes.any((c)=>c<32||c==127))throw const CvFileFailure('اختر ملف PDF باسم صالح');
 final n=await f.length();
 if(n<5||n>maxPdfBytes)throw const CvFileFailure('يجب ألا يتجاوز ملف PDF خمسة ميغابايت');
 final bytes=<int>[];
 await for(final chunk in f.openRead()){
  if(bytes.length+chunk.length>maxPdfBytes)throw const CvFileFailure('حجم الملف يتجاوز الحد المسموح');
  bytes.addAll(chunk);
 }
 if(bytes.length!=n||bytes.length<5||String.fromCharCodes(bytes.take(5))!='%PDF-')throw const CvFileFailure('الملف ليس PDF صالحًا للرفع');
 final response=await api.call(replaceId==null?'UploadCandidateCv':'ReplaceCandidateCv',path:replaceId==null?{}:{'id':replaceId},headers:{'X-File-Name':Uri.encodeComponent(name)},pdf:bytes);
 if(response is! Json||response['id'] is! String||!const ['Clean','Quarantined','Rejected'].contains(response['status']))throw const FormatException('CV response');
 return response;
}
String cvStatus(Object? status)=>switch(status){'Clean'=>'جاهزة للتقديم','Quarantined'=>'بانتظار الفحص','Rejected'=>'مرفوضة',_=>'غير معروفة'};
class CvPage extends StatefulWidget{
 final MobileApi api;
 final PickPdf picker;
 const CvPage({super.key,required this.api,this.picker=pickDevicePdf});
 @override State<CvPage> createState()=>_CvPageState();
}
class _CvPageState extends State<CvPage>{
 bool busy=false;String? error,notice;List<Json> items=[];
 @override void initState(){super.initState();load();}
 Future<void> load()async{
 if(busy)return;setState(()=>busy=true);
 try{final r=await widget.api.call('ListCandidateCvs');if(mounted)setState((){items=records(r);error=null;});}
 catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> upload({String? replaceId})async{
 if(busy)return;setState((){busy=true;error=null;notice=null;});
 try{final r=await uploadPickedCv(widget.api,widget.picker,replaceId:replaceId);if(r!=null&&mounted){setState(()=>notice=cvStatus(r['status']));}}
 catch(e){if(mounted)setState(()=>error=e is CvFileFailure?e.message:msg(e));return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 Future<void> mutate(Json item,String operation)async{
 if(busy)return;
 if(operation=='DeleteCandidateCv'){
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:const Text('حذف السيرة الذاتية؟'),content:Text('حذف ${textValue(item['name'])} من حسابك. قد يرفض الخادم إذا كان الملف مرتبطًا بطلب.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),TextButton(onPressed:()=>Navigator.pop(c,true),child:const Text('حذف'))]));
 if(yes!=true||!mounted)return;
 }
 setState((){busy=true;error=null;notice=null;});
 try{await widget.api.call(operation,path:{'id':item['id']});}
 catch(e){if(mounted)setState(()=>error=msg(e));return;}
 finally{if(mounted)setState(()=>busy=false);}
 if(mounted)await load();
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:cvFrame(ListView(padding:EdgeInsets.zero,children:[
 action('رفع ملف PDF',busy?null:()=>upload()),
 const Text('PDF فقط، حتى 5 ميغابايت. التقديم متاح بعد اكتمال فحص الخادم.'),
 if(busy)const LinearProgressIndicator(),
 if(error!=null)Text(error!),
 if(notice!=null)Text(notice!),
 if(!busy&&items.isEmpty&&error==null)const Text('لا توجد سير ذاتية'),
 for(final r in items)Card(child:Padding(padding:const EdgeInsets.all(8),child:Column(crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 Text(textValue(r['name'])),Text(cvStatus(r['status'])),
 Wrap(children:[
 if(r['status']=='Clean'&&documentNativeAvailable)TextButton(onPressed:busy?null:()=>Navigator.push(context,MaterialPageRoute(builder:(_)=>CvDocumentPage(api:widget.api,ownId:r['id']))),child:const Text('معاينة وتنزيل')),
 if(r['status']=='Quarantined')TextButton(onPressed:busy?null:()=>mutate(r,'RescanCandidateCv'),child:const Text('إعادة الفحص')),
 TextButton(onPressed:busy?null:()=>upload(replaceId:r['id']),child:const Text('استبدال')),
 TextButton(onPressed:busy?null:()=>mutate(r,'DeleteCandidateCv'),child:const Text('حذف')),
 ]),
 ]))),
 TextButton(onPressed:busy?null:load,child:const Text('تحديث القائمة')),
 ]),()=>Navigator.pop(context))));
}
