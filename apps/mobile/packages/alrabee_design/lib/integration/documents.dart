import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'api.dart';
import 'display.dart';

const documentLimit=5*1024*1024;
const exportLimit=10*1024*1024;
const documentChannel=MethodChannel('com.alrabee/documents');
bool get documentNativeAvailable=>!kIsWeb&&const [TargetPlatform.android,TargetPlatform.iOS].contains(defaultTargetPlatform);

Uint8List checkedPdf(Object? value){
 if(value is! Uint8List&&value is! List<int>)throw const FormatException('PDF response');
 final b=value as List<int>;
 if(b.length<5||b.length>documentLimit||String.fromCharCodes(b.take(5))!='%PDF-')throw const FormatException('Invalid PDF');
 return Uint8List.fromList(b);
}

Future<Uint8List> readCv(MobileApi api,{String? ownId,String? jobId,String? applicationId,bool consent=false})async{
 if(!api.signedIn)throw const ApiFailure(401);
 if(api.role==AppRole.candidate&&ownId!=null&&jobId==null&&applicationId==null){
 return checkedPdf(await api.call('DownloadCandidateCv',path:{'id':ownId}));
 }
 if(api.role==AppRole.admin&&ownId==null&&jobId!=null&&applicationId!=null&&consent&&api.hasPermission('ManageApplications')&&api.hasPermission('ReadCandidateDocuments')){
 return checkedPdf(await api.call('DownloadApplicationCv',path:{'job':jobId,'application':applicationId}));
 }
 throw const ApiFailure(403);
}

Future<bool> savePersonalFile(MobileApi api,Uint8List bytes,{required bool pdf})async{
 if(!api.signedIn||api.role==AppRole.admin||pdf&&api.role!=AppRole.candidate)throw const ApiFailure(403);
 if(!documentNativeAvailable)throw UnsupportedError('Native export');
 if(bytes.isEmpty||bytes.length>(pdf?documentLimit:exportLimit))throw const FormatException('Export size');
 if(pdf)checkedPdf(bytes);
 final saved=await documentChannel.invokeMethod<bool>('save',{'bytes':bytes,'kind':pdf?'pdf':'json'});
 return saved==true;
}

class CvDocumentPage extends StatefulWidget{
 final MobileApi api;final String? ownId,jobId,applicationId;final bool consent;
 const CvDocumentPage({super.key,required this.api,this.ownId,this.jobId,this.applicationId,this.consent=false});
 @override State<CvDocumentPage> createState()=>_CvDocumentPageState();
}
class _CvDocumentPageState extends State<CvDocumentPage> with WidgetsBindingObserver{
 Uint8List? bytes;
 MemoryImage? image;
 int page=0,count=0,generation=0;
 bool busy=false;String? error,notice;
 bool get allowed=>widget.api.signedIn&&(widget.api.role==AppRole.candidate&&widget.ownId!=null||widget.api.role==AppRole.admin&&widget.consent&&widget.api.hasPermission('ManageApplications')&&widget.api.hasPermission('ReadCandidateDocuments'));
 @override void initState(){super.initState();WidgetsBinding.instance.addObserver(this);load();}
 void clearPreview(){generation++;bytes?.fillRange(0,bytes!.length,0);bytes=null;image?.evict();image=null;count=0;page=0;}
 @override void didChangeAppLifecycleState(AppLifecycleState state){
 if(widget.api.role==AppRole.admin&&(state==AppLifecycleState.paused||state==AppLifecycleState.hidden)){setState(clearPreview);}
 }
 @override void dispose(){WidgetsBinding.instance.removeObserver(this);clearPreview();super.dispose();}
 Future<void> load()async{
 if(busy||!allowed||!documentNativeAvailable)return;
 setState((){busy=true;error=null;notice=null;clearPreview();});
 final epoch=generation;
 try{
 final data=await readCv(widget.api,ownId:widget.ownId,jobId:widget.jobId,applicationId:widget.applicationId,consent:widget.consent);
 if(!mounted||!allowed||epoch!=generation){data.fillRange(0,data.length,0);return;}
 bytes?.fillRange(0,bytes!.length,0);bytes=data;
 await render(0);
 }catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> render(int index)async{
 if(bytes==null||!allowed)return;
 final source=bytes;
 final result=await documentChannel.invokeMapMethod<String,dynamic>('renderPdf',{'bytes':source,'page':index});
 final picture=result?['image'],pages=result?['count'];
 if(picture is! Uint8List||picture.isEmpty||pages is! int||pages<=0||index<0||index>=pages)throw const FormatException('PDF preview');
 if(mounted&&allowed&&identical(source,bytes))setState((){image?.evict();page=index;count=pages;image=MemoryImage(picture);});
 }
 Future<void> navigate(int index)async{
 if(busy||index<0||index>=count||!allowed)return;
 setState((){busy=true;error=null;});
 try{await render(index);}catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 Future<void> save()async{
 if(busy||!allowed||bytes==null||widget.api.role!=AppRole.candidate)return;
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:const Text('حفظ نسخة من سيرتك؟'),content:const Text('اختر مكانًا آمنًا؛ النسخة المحفوظة خارج التطبيق لا تخضع للتحكم في الوصول الخاص به.'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),FilledButton(onPressed:()=>Navigator.pop(c,true),child:const Text('اختيار مكان الحفظ'))]));
 if(yes!=true||!mounted||!allowed)return;
 setState((){busy=true;error=null;notice=null;});
 try{if(await savePersonalFile(widget.api,bytes!,pdf:true)&&mounted)setState(()=>notice='تم حفظ النسخة');}
 catch(e){if(mounted)setState(()=>error=msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 @override Widget build(BuildContext context)=>Scaffold(appBar:AppBar(title:const Text('معاينة السيرة الذاتية')),body:Column(children:[
 if(!allowed)const Padding(padding:EdgeInsets.all(16),child:Text('لا تملك صلاحية الوصول'))
 else if(!documentNativeAvailable)const Padding(padding:EdgeInsets.all(16),child:Text('المعاينة الأصلية متاحة على Android وiOS فقط'))
 else...[
 if(busy)const LinearProgressIndicator(),
 if(error!=null)Padding(padding:const EdgeInsets.all(8),child:Text(error!)),
 if(notice!=null)Text(notice!),
 if(widget.api.role==AppRole.admin)const Padding(padding:EdgeInsets.all(8),child:Text('عرض داخلي فقط، دون حفظ أو مشاركة من التطبيق.')),
 if(image!=null)...[
 Expanded(child:InteractiveViewer(minScale:1,maxScale:4,child:Center(child:Image(image:image!,fit:BoxFit.contain,gaplessPlayback:false,errorBuilder:(c,e,_)=>const Text('تعذر عرض هذه الصفحة على جهازك. يمكنك إعادة التحميل.'))))),
 Row(mainAxisAlignment:MainAxisAlignment.center,children:[
 IconButton(tooltip:'السابق',onPressed:busy||page==0?null:()=>navigate(page-1),icon:const Icon(Icons.navigate_before)),
 Text('${page+1} / $count'),
 IconButton(tooltip:'التالي',onPressed:busy||page+1>=count?null:()=>navigate(page+1),icon:const Icon(Icons.navigate_next)),
 ]),
 ]else const Spacer(),
 if(widget.api.role==AppRole.candidate&&image!=null)FilledButton(onPressed:busy?null:save,child:const Text('حفظ نسخة PDF')),
 TextButton(onPressed:busy?null:load,child:const Text('إعادة التحميل')),
 ],
 ]));
}
