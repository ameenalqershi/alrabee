import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';

enum AccountMode { register, confirm, resend, recover, reset }
String accountOperation(AccountMode mode)=>switch(mode){
 AccountMode.register=>'RegisterAccount',
 AccountMode.confirm=>'ConfirmEmail',
 AccountMode.resend=>'ResendVerification',
 AccountMode.recover=>'RequestPasswordRecovery',
 AccountMode.reset=>'CompletePasswordRecovery',
};
bool validEmail(String email)=>email.length<=254&&RegExp(r'^[!-~]+@[!-~]+\.[!-~]+$').hasMatch(email)&&email.split('@').length==2;
bool validPassword(String password)=>password.length>=12&&password.length<=128;
bool validPhone(String phone)=>phone.isEmpty||RegExp(r'^\+[1-9][0-9]{6,14}$').hasMatch(normalizePhone(phone));
Json accountPayload(AccountMode mode,AppRole role,{String email='',String name='',String phone='',String password='',String token=''}){
 if(role==AppRole.admin)throw const ApiFailure(403);
 if([AccountMode.register,AccountMode.recover,AccountMode.resend].contains(mode)&&!validEmail(email.trim()))throw const FormatException('Email');
 if([AccountMode.register,AccountMode.confirm,AccountMode.reset].contains(mode)&&!validPassword(password))throw const FormatException('Password');
 if(mode==AccountMode.register){
  if(name.trim().isEmpty||name.trim().length>160||!validPhone(phone.trim()))throw const FormatException('Account fields');
  return {'email':email.trim(),'displayName':name.trim(),'accountKind':role==AppRole.candidate?'Candidate':'Employer','password':password,if(phone.trim().isNotEmpty)'phoneNumber':normalizePhone(phone.trim())};
 }
 if(mode==AccountMode.confirm||mode==AccountMode.reset){
  if(token.trim().isEmpty||token.trim().length>64)throw const FormatException('Token');
  return {'token':token.trim(),'password':password};
 }
 return {'email':email.trim()};
}

class AccountPage extends StatefulWidget{
 final MobileApi api;final AccountMode mode;
 const AccountPage({super.key,required this.api,required this.mode});
 @override State<AccountPage> createState()=>_AccountPageState();
}
class _AccountPageState extends State<AccountPage>{
 final email=TextEditingController(),name=TextEditingController(),phone=TextEditingController(),password=TextEditingController(),repeat=TextEditingController(),token=TextEditingController();
 bool busy=false,done=false;String? error;
 AccountMode get mode=>widget.mode;
 bool get needsEmail=>[AccountMode.register,AccountMode.recover,AccountMode.resend].contains(mode);
 bool get needsPassword=>[AccountMode.register,AccountMode.confirm,AccountMode.reset].contains(mode);
 bool get needsToken=>mode==AccountMode.confirm||mode==AccountMode.reset;
 String get frame=>switch(mode){
 AccountMode.register=>widget.api.role==AppRole.employer?'registerEmployer':'register',
 AccountMode.confirm=>'confirm',AccountMode.resend||AccountMode.recover=>'recover',AccountMode.reset=>'reset',
 };
 String get title=>switch(mode){
 AccountMode.register=>'إنشاء حساب',AccountMode.confirm=>'تأكيد الحساب',AccountMode.resend=>'إعادة إرسال التحقق',AccountMode.recover=>'إرسال تعليمات الاستعادة',AccountMode.reset=>'تغيير كلمة المرور',
 };
 @override void dispose(){for(final c in [email,name,phone,password,repeat,token]){c.clear();c.dispose();}super.dispose();}
 Future<void> submit()async{
 if(busy||done)return;
 Json payload;
 try{
 if(needsPassword&&password.text!=repeat.text)throw const FormatException('Password confirmation');
 if(mode==AccountMode.register&&!validPhone(phone.text.trim())){setState(()=>error='أدخل رقم الهاتف مع رمز الدولة، مثل ${ltr('+967771234567')}.');return;}
 payload=accountPayload(mode,widget.api.role,email:email.text,name:name.text,phone:phone.text,password:password.text,token:token.text);
 }catch(_){setState(()=>error='تحقق من الحقول. كلمة المرور من 12 إلى 128 حرفًا ويجب تطابق التأكيد.');return;}
 setState((){busy=true;error=null;});
 try{
 await widget.api.call(accountOperation(mode),body:payload);
 if(mounted){password.clear();repeat.clear();token.clear();setState(()=>done=true);}
 }catch(e){if(mounted)setState(()=>error=needsToken&&e is ApiFailure&&e.status==400?'الرمز غير صحيح أو انتهت صلاحيته، أو أن كلمة المرور لا تستوفي الشروط.':msg(e));}
 finally{if(mounted)setState(()=>busy=false);}
 }
 void next(AccountMode target)=>Navigator.pushReplacement(context,MaterialPageRoute(builder:(_)=>AccountPage(api:widget.api,mode:target)));
 Widget field(TextEditingController c,String title,{bool secret=false,int? limit,TextInputType? keyboard})=>TextField(controller:c,obscureText:secret,enableSuggestions:!secret,autocorrect:!secret,enabled:!busy,maxLength:limit,keyboardType:keyboard,decoration:InputDecoration(labelText:title));
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:accountFrame(frame,ListView(padding:EdgeInsets.zero,children:[
 if(done)...[
 Text(switch(mode){AccountMode.register||AccountMode.resend=>'إذا كانت البيانات مؤهلة فستصلك تعليمات التحقق عبر البريد.',AccountMode.recover=>'إذا كان الحساب مؤهلاً فستصلك تعليمات الاستعادة عبر البريد.',AccountMode.confirm=>'تم تأكيد الحساب. يمكنك تسجيل الدخول الآن.',AccountMode.reset=>'تم تغيير كلمة المرور. يمكنك تسجيل الدخول الآن.'}),
 if(mode==AccountMode.register||mode==AccountMode.resend)action('لدي رمز التحقق',()=>next(AccountMode.confirm)),
 if(mode==AccountMode.recover)action('لدي رمز الاستعادة',()=>next(AccountMode.reset)),
 ]else...[
 if(mode==AccountMode.register)...[
 if(widget.api.role==AppRole.employer)const Text('أنشئ حساب مسؤول التواصل أولاً. تُسجّل بيانات جهة العمل بعد التحقق وتسجيل الدخول.'),
 field(name,widget.api.role==AppRole.employer?'اسم مسؤول التواصل':'الاسم الكامل',limit:160),
 ],
 if(needsEmail)field(email,'البريد الإلكتروني',limit:254,keyboard:TextInputType.emailAddress),
 if(mode==AccountMode.register)field(phone,'الهاتف مع رمز الدولة (اختياري)',limit:20,keyboard:TextInputType.phone),
 if(needsToken)field(token,mode==AccountMode.confirm?'رمز تأكيد البريد':'رمز الاستعادة',secret:true,limit:64),
 if(needsPassword)...[
 if(mode==AccountMode.confirm)const Text('اختر كلمة المرور النهائية بعد التحقق من بريدك.'),
 field(password,'كلمة المرور',secret:true,limit:128),
 field(repeat,'تأكيد كلمة المرور',secret:true,limit:128),
 ],
 if(error!=null)Text(error!),
 action(busy?'جارٍ التنفيذ':title,busy?null:submit),
 if(mode==AccountMode.confirm)TextButton(onPressed:busy?null:()=>next(AccountMode.resend),child:const Text('إعادة إرسال رمز التحقق')),
 if(mode==AccountMode.recover)TextButton(onPressed:busy?null:()=>next(AccountMode.reset),child:const Text('لدي رمز الاستعادة')),
 ],
 TextButton(onPressed:busy?null:()=>Navigator.pop(context),child:const Text('عودة')),
 ]),()=>Navigator.pop(context))));
}
