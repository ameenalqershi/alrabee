import 'package:flutter/material.dart';
import '../generated/candidate_01.dart' as home;
import '../generated/candidate_02.dart' as jobs;
import '../generated/candidate_03.dart' as detail;
import '../generated/candidate_04.dart' as apply;
import '../generated/candidate_05.dart' as receipt;
import '../generated/candidate_06.dart' as applications;
import '../generated/candidate_07.dart' as saved;
import '../generated/candidate_09.dart' as login;
import '../generated/admin_a24.dart' as staff;
import '../generated/employer_r01.dart' as employer;
import '../generated/admin_a26.dart' as admin;
import '../generated/candidate_08.dart' as profile;
import '../generated/candidate_c16.dart' as applicationDetail;
import '../generated/candidate_c26.dart' as withdraw;
import '../generated/candidate_c22.dart' as notification;
import '../generated/employer_r02.dart' as staffingFormDesign;
import '../generated/employer_r03.dart' as employerDetail;
import '../generated/employer_r04.dart' as clarify;
import '../generated/employer_r05.dart' as staffingReceipt;
import '../generated/employer_r06.dart' as cancelRequest;
import '../generated/admin_a27.dart' as staffDetail;
import '../generated/admin_a28.dart' as staffDecision;
import '../generated/admin_a29.dart' as jobCreate;
import '../generated/admin_a30.dart' as jobPublish;
import '../generated/admin_a31.dart' as jobEdit;
import '../generated/admin_a32.dart' as jobClose;
import '../generated/candidate_10.dart' as registration;
import '../generated/shared_s01.dart' as confirmation;
import '../generated/shared_s02.dart' as recovery;
import '../generated/shared_s03.dart' as reset;
import '../generated/employer_r10.dart' as employerRegistration;
import '../generated/candidate_c18.dart' as cv;
import '../generated/employer_r07.dart' as employerMessages;
import '../generated/employer_r08.dart' as organization;
import '../generated/employer_r09.dart' as employerNotifications;
import '../generated/admin_a37.dart' as staffMessages;
import '../generated/admin_a33.dart' as staffCandidates;
import '../generated/admin_a34.dart' as staffCandidateDetail;
import '../generated/admin_a35.dart' as staffApplicationDecision;
import '../generated/admin_a36.dart' as staffInterview;
import '../generated/candidate_c17.dart' as candidateInterview;
import '../generated/candidate_c19.dart' as experience;
import '../generated/candidate_c20.dart' as education;
import '../generated/candidate_c21.dart' as skills;
import '../generated/candidate_c23.dart' as privacy;
import '../generated/candidate_c24.dart' as preferences;
import '../generated/candidate_c25.dart' as report;
import '../generated/shared_s04.dart' as sessions;
import '../generated/admin_a01.dart' as console01;
import '../generated/admin_a05.dart' as console05;
import '../generated/admin_a06.dart' as console06;
import '../generated/admin_a07.dart' as console07;
import '../generated/admin_a08.dart' as console08;
import '../generated/admin_a12.dart' as console12;
import '../generated/admin_a13.dart' as console13;
import '../generated/admin_a14.dart' as console14;
import '../generated/admin_a17.dart' as console17;
import '../generated/admin_a18.dart' as console18;
import '../generated/admin_a19.dart' as console19;
import '../generated/admin_a21.dart' as console21;
import '../generated/admin_a23.dart' as console23;
import '../generated/admin_a38.dart' as console38;
import '../generated/admin_a09.dart' as review09;
import '../generated/admin_a10.dart' as review10;
import '../generated/admin_a11.dart' as review11;
import '../generated/admin_a39.dart' as review39;
import '../generated/shared_s07.dart' as state07;
import '../generated/shared_s08.dart' as state08;
import '../generated/shared_s09.dart' as state09;
import '../generated/shared_s10.dart' as state10;
import '../generated/shared_s11.dart' as state11;
import '../generated/shared_s12.dart' as state12;
import '../generated/shared_s13.dart' as state13;
import '../generated/admin_a02.dart' as accountReview02;
import '../generated/admin_a03.dart' as accountReview03;
import '../generated/admin_a04.dart' as accountReview04;
import '../generated/admin_a22.dart' as accountReview22;
import '../generated/admin_a15.dart' as ready0;
import '../generated/admin_a16.dart' as ready1;
import '../generated/admin_a20.dart' as ready2;
import '../generated/shared_s05.dart' as ready3;
import '../generated/shared_s06.dart' as ready4;
import 'live_chrome.dart';
export '../generated/job_card.g.dart';

typedef Slots = Map<String,Widget>;
const ink=Color(0xff202124), orange=Color(0xffea580c);
const confidential='جهة العمل سرية';
const hidden= SizedBox.shrink();
Widget slot(double y,double height,Widget child,{double x=24,double width=342})=>Positioned(left:x,top:y,width:width,height:height,child:Material(type:MaterialType.transparency,child:child));
Widget input(TextEditingController controller,String hint,{Key? key,bool secret=false,bool enabled=true,TextInputType? keyboard,ValueChanged<String>? onSubmit})=>TextField(key:key,controller:controller,enabled:enabled,obscureText:secret,keyboardType:keyboard,onSubmitted:onSubmit,decoration:InputDecoration(hintText:hint,filled:true,fillColor:Colors.white,border:OutlineInputBorder(borderRadius:BorderRadius.circular(12))));
Widget action(String title,VoidCallback? tap,{bool secondary=false})=>secondary?OutlinedButton(onPressed:tap,child:Text(title)):FilledButton(style:FilledButton.styleFrom(backgroundColor:ink,foregroundColor:Colors.white,shape:RoundedRectangleBorder(borderRadius:BorderRadius.circular(12))),onPressed:tap,child:Text(title));
Widget line(String value,{double size=16,bool bold=false})=>Align(alignment:Alignment.centerRight,child:Text(value,maxLines:2,overflow:TextOverflow.ellipsis,style:TextStyle(fontSize:size,fontWeight:bold?FontWeight.w700:FontWeight.w400,color:ink)));
Widget bottom(VoidCallback back)=>slot(766,78,Material(color:Colors.white,child:Center(child:TextButton.icon(onPressed:back,icon:const Icon(Icons.arrow_back),label:const Text('عودة للقائمة')))),x:0,width:390);

/// The original generated 390x844 frame remains the source of chrome and geometry.
/// Scroll the outer viewport for keyboard / compact screens; live lists scroll within slots.
class FigmaViewport extends StatelessWidget{
 final Widget child;
 const FigmaViewport({super.key,required this.child});
 @override Widget build(BuildContext context)=>SafeArea(child:LayoutBuilder(builder:(context,c){
  final scale=(c.maxWidth/390).clamp(0.5,1.5).toDouble();
  return SingleChildScrollView(child:Center(child:SizedBox(width:390*scale,height:844*scale,child:FittedBox(fit:BoxFit.fill,child:SizedBox(width:390,height:844,child:FigmaLiveChrome(child:child))))));
 }));
}
Widget jobsFrame({required bool isHome,required Widget search,required Widget filters,required Widget results,required VoidCallback back}){
 final Slots slots={
  if(isHome)...{'24:194':slot(194,116,search),'24:328':slot(328,44,filters),'140:328':hidden,'256:328':hidden,'24:430':slot(430,328,results),'24:590':hidden}
  else ...{'24:170':slot(170,54,search),'24:240':slot(240,44,filters),'140:240':hidden,'256:240':hidden,'24:326':slot(326,430,results),'24:486':hidden},
  '0:766':bottom(back),
 };
 return isHome?home.AlrabeeCandidateScreen01(slots:slots):jobs.AlrabeeCandidateScreen02(slots:slots);
}
Widget loginFrame({required bool isStaff,required Widget email,required Widget password,required Widget code,required Widget submit,required Widget error,required VoidCallback back}){
 return isStaff?staff.AlrabeeAdminScreenA24(slots:{
 '24:218':slot(218,54,email),'24:298':slot(298,54,password),
 '24:440':slot(365,380,ListView(padding:EdgeInsets.zero,children:[code,const SizedBox(height:16),submit,error,TextButton(onPressed:back,child:const Text('عودة'))])),
 }):login.AlrabeeCandidateScreen09(slots:{
 '24:207':slot(207,54,email),'24:277':slot(277,54,password),'24:365':slot(365,390,ListView(padding:EdgeInsets.zero,children:[submit,error])),
 '0:766':bottom(back),
 });
}
Widget detailFrame({required String title,required String subtitle,required String type,required Widget description,required Widget applyButton,required Widget saveButton,required VoidCallback back})=>detail.AlrabeeCandidateScreen03(slots:{
 '24:118':slot(118,35,line(title,size:23,bold:true)),'24:160':slot(160,28,line(subtitle,size:14)),
 '242:200':slot(200,36,line(type),x:24,width:342),'24:254':slot(254,300,description),
 '24:580':slot(580,48,applyButton),'24:640':slot(640,48,saveButton),'0:766':bottom(back),
});
Widget recordsFrame(String kind,Widget content,VoidCallback back,{VoidCallback? create}){
 switch(kind){
 case 'staffjobs':return review09.AlrabeeAdminScreenA09(slots:{'24:192':slot(194,552,content),for(final x in [24,110,196,282])'$x:258':hidden,for(final y in [310,426,542,678])'24:$y':hidden,'0:766':bottom(back)});
 case 'saved':return saved.AlrabeeCandidateScreen07(slots:{'24:208':slot(208,548,content),'24:368':hidden,'24:528':hidden,'0:766':bottom(back)});
 case 'applications':return applications.AlrabeeCandidateScreen06(slots:{'24:210':slot(210,546,content),'24:336':hidden,'24:462':hidden,'0:766':bottom(back)});
 case 'employer':return employer.AlrabeeEmployerScreenR01(slots:{'24:194':hidden,'24:266':slot(194,440,content),'24:386':hidden,'24:506':hidden,'24:650':slot(650,48,action('طلب احتياج جديد',create)),'0:766':bottom(back)});
 default:return admin.AlrabeeAdminScreenA26(slots:{'24:194':hidden,'24:266':slot(194,560,content),'24:386':hidden,'24:506':hidden,'24:650':hidden,'0:766':bottom(back)});
 }
}
Widget applicationFrame({required Widget form,required VoidCallback back})=>apply.AlrabeeCandidateScreen04(slots:{
 '24:160':slot(160,25,line(confidential)),'24:207':slot(207,540,form),'24:277':hidden,'24:347':hidden,'24:417':hidden,'24:487':hidden,'24:575':hidden,'0:766':bottom(back),
});
Widget receiptFrame(String id,VoidCallback back)=>receipt.AlrabeeCandidateScreen05(slots:{
 '24:386':slot(386,60,line('رقم الطلب: $id',size:12)),'24:460':slot(460,48,action('عودة',back)),'24:520':hidden,'0:766':bottom(back),
});

/// Replace all content-bearing slots below the original heading; leave branded
/// header and navigation geometry from the source frame intact.
Widget operationFrame(String kind,Widget content,VoidCallback back,{String? subtitle}){
 final Slots s={'0:766':bottom(back),'24:152':subtitle==null?hidden:slot(152,38,line(subtitle,size:14))};
 switch(kind){
 case 'profile':
  return profile.AlrabeeCandidateScreen08(slots:{'24:160':slot(160,28,line('بيانات حسابك',size:14)),'24:207':slot(207,540,content),'24:277':hidden,'24:347':hidden,'24:417':hidden,'24:487':hidden,'24:575':hidden,'0:766':bottom(back)});
 case 'staffingForm':
  return staffingFormDesign.AlrabeeEmployerScreenR02(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,518,538,622])'24:$y':hidden});
 case 'staffingReceipt':
  return staffingReceipt.AlrabeeEmployerScreenR05(slots:{...s,'24:550':slot(550,48,action('عودة إلى الطلبات',back))});
 case 'employerDetail':
  return employerDetail.AlrabeeEmployerScreenR03(slots:{...s,'24:214':slot(194,552,content),'24:334':hidden,'24:454':hidden,'24:620':hidden});
 case 'staffDetail':
  return staffDetail.AlrabeeAdminScreenA27(slots:{...s,'24:214':slot(194,552,content),'24:334':hidden,'24:454':hidden,'24:620':hidden});
 case 'clarify':
  return clarify.AlrabeeEmployerScreenR04(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,462])'24:$y':hidden});
 case 'cancelRequest':
  return cancelRequest.AlrabeeEmployerScreenR06(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,450])'24:$y':hidden});
 case 'staffDecision':
  return staffDecision.AlrabeeAdminScreenA28(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,462])'24:$y':hidden});
 case 'applicationDetail':
  return applicationDetail.AlrabeeCandidateScreenC16(slots:{...s,'24:194':hidden,'140:194':hidden,'256:194':hidden,'24:252':slot(194,552,content),'24:372':hidden,'24:492':hidden,'24:650':hidden});
 case 'withdraw':
  return withdraw.AlrabeeCandidateScreenC26(slots:{...s,'24:560':slot(520,142,content),'24:620':hidden});
 case 'notifications':
  return notification.AlrabeeCandidateScreenC22(slots:{...s,'24:192':slot(194,552,content),for(final y in [258,310,426,542,678])'24:$y':hidden,'110:258':hidden,'196:258':hidden});
 case 'jobCreate':
  return jobCreate.AlrabeeAdminScreenA29(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,518,538,622])'24:$y':hidden});
 case 'jobReview':return review10.AlrabeeAdminScreenA10(slots:{...s,'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden});
 case 'jobReviewDecision':return review11.AlrabeeAdminScreenA11(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,462])'24:$y':hidden});
 case 'cancelDecision':return review39.AlrabeeAdminScreenA39(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden});
 case 'jobPublish':
  return jobPublish.AlrabeeAdminScreenA30(slots:{...s,'24:214':slot(194,552,content),'24:334':hidden,'24:454':hidden,'24:620':hidden});
 case 'jobEdit':
  return jobEdit.AlrabeeAdminScreenA31(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,518,538,622])'24:$y':hidden});
 case 'jobClose':
  return jobClose.AlrabeeAdminScreenA32(slots:{...s,'24:550':slot(490,210,content)});
 default:throw ArgumentError.value(kind);
 }
}

Widget accountFrame(String kind,Widget form,VoidCallback back){
 switch(kind){
 case 'register':
  return registration.AlrabeeCandidateScreen10(slots:{'24:207':slot(198,552,form),for(final y in [277,347,417,505])'24:$y':hidden,'0:766':bottom(back)});
 case 'registerEmployer':
  return employerRegistration.AlrabeeEmployerScreenR10(slots:{'24:198':slot(194,552,form),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden});
 case 'confirm':
  return confirmation.AlrabeeSharedScreenS01(slots:{'24:198':slot(194,552,form),'24:218':hidden,'24:440':hidden});
 case 'recover':
  return recovery.AlrabeeSharedScreenS02(slots:{'24:198':slot(194,552,form),'24:218':hidden,'24:440':hidden});
 case 'reset':
  return reset.AlrabeeSharedScreenS03(slots:{'24:198':slot(194,552,form),for(final y in [218,278,298,440])'24:$y':hidden});
 default:throw ArgumentError.value(kind);
 }
}

Widget cvFrame(Widget content,VoidCallback back)=>cv.AlrabeeCandidateScreenC18(slots:{'24:192':slot(192,564,content),'24:258':hidden,'110:258':hidden,'196:258':hidden,'24:310':hidden,'24:426':hidden,'24:542':hidden,'24:678':hidden,'0:766':bottom(back)});

Widget employerFrame(String kind,Widget content,VoidCallback back,{String? subtitle}){
 final Slots s={'0:766':bottom(back),'24:152':subtitle==null?hidden:slot(152,40,line(subtitle,size:14))};
 switch(kind){
 case 'organization':
 return organization.AlrabeeEmployerScreenR08(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,518,538,622])'24:$y':hidden});
 case 'messages':
 return employerMessages.AlrabeeEmployerScreenR07(slots:{...s,'24:214':slot(194,552,content),'24:334':hidden,'24:454':hidden,'24:620':hidden});
 case 'staffMessages':
 return staffMessages.AlrabeeAdminScreenA37(slots:{...s,'24:214':slot(194,552,content),'24:334':hidden,'24:454':hidden,'24:620':hidden});
 case 'employerNotifications':
 return employerNotifications.AlrabeeEmployerScreenR09(slots:{...s,'24:194':slot(194,552,content),for(final y in [266,386,506,650])'24:$y':hidden});
 default:throw ArgumentError.value(kind);
 }
}

Widget recruitmentFrame(String kind,Widget content,VoidCallback back,{String? subtitle}){
 final Slots s={'0:766':bottom(back),'24:152':subtitle==null?hidden:slot(152,40,line(subtitle,size:14))};
 switch(kind){
 case 'staffCandidates':
 return staffCandidates.AlrabeeAdminScreenA33(slots:{...s,'24:194':slot(194,552,content),for(final y in [266,386,506,650])'24:$y':hidden});
 case 'staffCandidateDetail':
 return staffCandidateDetail.AlrabeeAdminScreenA34(slots:{...s,'24:214':slot(194,552,content),for(final y in [334,454,620])'24:$y':hidden});
 case 'staffApplicationDecision':
 return staffApplicationDecision.AlrabeeAdminScreenA35(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden});
 case 'staffInterview':
 return staffInterview.AlrabeeAdminScreenA36(slots:{...s,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,518,538,622])'24:$y':hidden});
 case 'candidateInterview':
 return candidateInterview.AlrabeeCandidateScreenC17(slots:{...s,'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden});
 default:throw ArgumentError.value(kind);
 }
}

Widget profileSectionFrame(String kind,Widget content,VoidCallback back){
 final Slots slots={'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden,'0:766':bottom(back)};
 return switch(kind){
 'experience'=>experience.AlrabeeCandidateScreenC19(slots:slots),
 'education'=>education.AlrabeeCandidateScreenC20(slots:slots),
 'skills'=>skills.AlrabeeCandidateScreenC21(slots:slots),
 _=>throw ArgumentError.value(kind),
 };
}

Widget settingsFrame(String kind,Widget content,VoidCallback back,{String? title}){
 // Privacy and notification settings serve every public account, so they use the shared account header
 // instead of the candidate one.
 final account=title==null?const {'privacy':'الخصوصية وبياناتي','preferences':'تفضيلات الإشعارات'}[kind]:null;
 if(account!=null)return settingsFrame('sessions',content,back,title:account);
 final Slots cards={if(title!=null)...{'24:112':slot(112,36,line(title,size:23,bold:true)),'24:152':hidden},'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden,'0:766':bottom(back)};
 return switch(kind){
 'privacy'=>privacy.AlrabeeCandidateScreenC23(slots:cards),
 'preferences'=>preferences.AlrabeeCandidateScreenC24(slots:cards),
 'sessions'=>sessions.AlrabeeSharedScreenS04(slots:cards),
 'report'=>report.AlrabeeCandidateScreenC25(slots:{'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden,'0:766':bottom(back)}),
 _=>throw ArgumentError.value(kind),
 };
}

Widget consoleFrame(String kind,Widget content,VoidCallback back){
 final Slots list={'24:192':slot(194,552,content),for(final x in [24,110,196,282])'$x:258':hidden,for(final y in [310,426,542,678])'24:$y':hidden,'0:766':bottom(back)};
 final Slots details={'24:152':hidden,'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden,'0:766':bottom(back)};
 final Slots form={'24:152':hidden,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden,'0:766':bottom(back)};
 final Slots stats={'24:212':slot(194,552,content),'201:212':hidden,'24:322':hidden,'201:322':hidden,'24:450':hidden,'24:688':hidden,'0:766':bottom(back)};
 return switch(kind){
 'dashboard'=>console01.AlrabeeAdminScreenA01(slots:stats),
 'organizations'=>console05.AlrabeeAdminScreenA05(slots:list),
 'organizationDetail'=>console06.AlrabeeAdminScreenA06(slots:details),
 'verification'=>console07.AlrabeeAdminScreenA07(slots:list),
 'organizationDecision'=>console08.AlrabeeAdminScreenA08(slots:form),
 'reports'=>console12.AlrabeeAdminScreenA12(slots:list),
 'reportDetail'=>console13.AlrabeeAdminScreenA13(slots:details),
 'reportDecision'=>console14.AlrabeeAdminScreenA14(slots:form),
 'audit'=>console17.AlrabeeAdminScreenA17(slots:list),
 'auditDetail'=>console18.AlrabeeAdminScreenA18(slots:details),
 'statistics'=>console19.AlrabeeAdminScreenA19(slots:stats),
 'privacyQueue'=>console21.AlrabeeAdminScreenA21(slots:list),
 'operations'=>console23.AlrabeeAdminScreenA23(slots:stats),
 'cancellations'=>console38.AlrabeeAdminScreenA38(slots:{'24:194':slot(194,552,content),for(final y in [266,386,506,650])'24:$y':hidden,'0:766':bottom(back)}),
 _=>throw ArgumentError.value(kind),
 };
}


enum SystemState { empty, offline, failed, forbidden, loading, success, expired }
Widget systemFrame(SystemState state,VoidCallback back,{VoidCallback? proceed,String? detail}){
 final slots=<String,Widget>{
 '24:560':slot(560,48,action(proceed==null&&state!=SystemState.success?'عودة':switch(state){SystemState.empty=>'إعادة البحث',SystemState.offline||SystemState.failed=>'إعادة المحاولة',SystemState.expired=>'تسجيل الدخول',SystemState.forbidden=>'عودة',SystemState.success=>'متابعة',_=>'عودة'},proceed??back)),
 '0:766':bottom(back),
 if(detail!=null)'24:378':slot(378,100,line(detail,size:15)),
 };
 return switch(state){
 SystemState.empty=>state07.AlrabeeSharedScreenS07(slots:slots),
 SystemState.offline=>state08.AlrabeeSharedScreenS08(slots:slots),
 SystemState.failed=>state09.AlrabeeSharedScreenS09(slots:slots),
 SystemState.forbidden=>state10.AlrabeeSharedScreenS10(slots:slots),
 SystemState.loading=>state11.AlrabeeSharedScreenS11(slots:{'24:202':slot(202,100,const Center(child:CircularProgressIndicator())),'24:328':hidden,'24:454':hidden,'24:580':hidden,'0:766':bottom(back)}),
 SystemState.success=>state12.AlrabeeSharedScreenS12(slots:slots),
 SystemState.expired=>state13.AlrabeeSharedScreenS13(slots:slots),
 };
}

Widget accountReviewFrame(String kind,Widget content,VoidCallback back){
 final common={'24:152':hidden,'0:766':bottom(back)};
 return switch(kind){
 'accountLookup'=>accountReview02.AlrabeeAdminScreenA02(slots:{...common,'24:192':slot(194,552,content),for(final x in [24,110,196,282])'$x:258':hidden,for(final y in [310,426,542,678])'24:$y':hidden}),
 'accountDetail'=>accountReview03.AlrabeeAdminScreenA03(slots:{...common,'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden}),
 'accountDecision'=>accountReview04.AlrabeeAdminScreenA04(slots:{...common,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,462])'24:$y':hidden}),
 'privacyDecision'=>accountReview22.AlrabeeAdminScreenA22(slots:{...common,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,462])'24:$y':hidden}),
 _=>throw ArgumentError.value(kind),
 };
}

Widget readinessFrame(String kind,Widget content,VoidCallback back,{String? title}){
 final common={if(title!=null)'24:112':slot(112,36,line(title,size:23,bold:true)),'24:152':hidden,'0:766':bottom(back)};
 final details={...common,'24:194':slot(194,552,content),'140:194':hidden,'256:194':hidden,for(final y in [252,372,492,650])'24:$y':hidden};
 return switch(kind){
 'permissions'=>ready0.AlrabeeAdminScreenA15(slots:details),
 'staffEnrollment'=>ready1.AlrabeeAdminScreenA16(slots:{...common,'24:198':slot(194,552,content),for(final y in [218,278,298,358,378,438,458,542])'24:$y':hidden}),
 'platform'=>ready2.AlrabeeAdminScreenA20(slots:details),
 'privacyInfo'=>ready3.AlrabeeSharedScreenS05(slots:details),
 'help'=>ready4.AlrabeeSharedScreenS06(slots:{...common,'24:192':slot(194,552,content),for(final x in [24,110,196])'$x:258':hidden,for(final y in [310,426,542,678])'24:$y':hidden}),
 _=>throw ArgumentError.value(kind),
 };
}
