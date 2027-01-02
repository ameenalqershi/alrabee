import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/account.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/directory.dart';
import 'package:alrabee_design/integration/display.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/integration/pickers.dart';

const me='00000000-0000-4000-8000-000000000001',other='00000000-0000-4000-8000-000000000002',job='00000000-0000-4000-8000-000000000003';
class Fixture extends MobileApi{
 final Future<dynamic> Function(String op,Map<String,String> path,Map<String,dynamic> query,Json? body) handler;final bool active;
 Fixture(AppRole role,this.handler,{this.active=true}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>active;
 @override String? get userId=>me;
 @override bool hasPermission(String permission)=>role==AppRole.admin;
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>handler(id,path,query,body);
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
Json advert()=>{'title':'Example job','city':'عدن','employmentType':'FullTime','workMode':'Hybrid','category':'صحة','minimumExperienceYears':0,'description':'Example','publishedAt':'2026-12-13T00:00:00Z'};
void main(){
 test('phone numbers are normalised without inventing a country',(){
 expect(normalizePhone('771234567'),'+967771234567');expect(normalizePhone('0771234567'),'+967771234567');
 expect(normalizePhone('00967 771-234-567'),'+967771234567');expect(normalizePhone('+٩٦٧٧٧١٢٣٤٥٦٧'),'+967771234567');
 expect(normalizePhone('0501234567'),'0501234567');
 expect(validPhone('771234567'),true);expect(validPhone('0501234567'),false);expect(validPhone(''),true);
 });
 test('interview timestamps carry the offset of the chosen zone',(){
 final day=DateTime(2027,1,10);
 expect(zonedTimestamp(day,const TimeOfDay(hour:9,minute:5),'Asia/Aden'),'2027-01-10T09:05:00+03:00');
 expect(zonedTimestamp(day,const TimeOfDay(hour:9,minute:5),'Asia/Dubai'),'2027-01-10T09:05:00+04:00');
 expect(()=>zonedTimestamp(day,const TimeOfDay(hour:9,minute:5),'Europe/London'),throwsFormatException);
 });
 test('audited actions are shown in Arabic and unknown ones stay readable',(){
 expect(actionText('Staff.LoginMfa'),'دخول موظف');expect(actionText('Future.Action'),'Future.Action');
 });
 testWidgets('directory filters and opens a company with its openings',(t)async{
 size(t);final queries=<Map<String,dynamic>>[];String? opened;
 final api=Fixture(AppRole.candidate,active:false,(op,p,q,b)async{
 if(op=='ListPublicOrganizations'){queries.add(q);return {'items':[{'id':other,'name':'Example company','city':'عدن','sector':'صحة','openJobs':1}],'next':null};}
 if(op=='ReadPublicOrganization')return {'organization':{'id':other,'name':'Example company','city':'عدن','openJobs':1},'summary':'About','jobs':[{'id':job,'title':'Example job','city':'عدن','employmentType':'FullTime'}]};
 throw StateError(op);
 });addTearDown(api.close);
 await t.pumpWidget(app(CompaniesPage(api:api,openJob:(_,id)async{opened=id;})));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField).first,'Example');await t.tap(find.widgetWithText(FilledButton,'بحث'));await t.pumpAndSettle();
 expect(queries.last['q'],'Example');expect(queries.last.containsKey('city'),false);
 await t.ensureVisible(find.text('Example company'));await t.tap(find.text('Example company'));await t.pumpAndSettle();
 expect(find.text('About'),findsOneWidget);
 await t.tap(find.text('Example job'));await t.pumpAndSettle();expect(opened,job);expect(t.takeException(),isNull);
 });
 testWidgets('staff permissions are replaced by name, and never one\'s own',(t)async{
 size(t);final writes=<Json?>[];
 final api=Fixture(AppRole.admin,(op,p,q,b)async{writes.add(b);expect(op,'ReplaceStaffPermissions');expect(p,{'userId':other});return null;});addTearDown(api.close);
 Json member(String id)=>{'userId':id,'displayName':'Example member','email':'m@example.invalid','enabled':true,'permissions':['ReadAudit']};
 await t.pumpWidget(app(StaffMemberPage(api:api,member:member(me))));await t.pumpAndSettle();
 await t.drag(find.byType(ListView),const Offset(0,-900));await t.pumpAndSettle();
 expect(find.text('حفظ الصلاحيات'),findsNothing);
 await t.pumpWidget(app(StaffMemberPage(key:UniqueKey(),api:api,member:member(other))));await t.pumpAndSettle();
 await t.tap(find.text('مراجعة الاحتياجات'));await t.pumpAndSettle();
 await t.drag(find.byType(ListView),const Offset(0,-900));await t.pumpAndSettle();
 await t.tap(find.text('حفظ الصلاحيات'));await t.pumpAndSettle();expect(writes,isEmpty);
 await t.tap(find.text('تأكيد'));await t.pumpAndSettle();
 expect(writes.single,{'permissions':['ReviewStaffing','ReadAudit']});
 });
 testWidgets('advertisement shows its facts and the candidate\'s own state',(t)async{
 size(t);final calls=<String>[];
 final api=Fixture(AppRole.candidate,(op,p,q,b)async{
 calls.add(op);
 if(op=='ReadPublicJob')return advert();
 if(op=='ListCandidateApplications')return {'items':[{'id':other,'jobId':job,'status':'Review'}],'next':null};
 if(op=='ListSavedJobs')return {'items':[{'jobId':job}],'next':null};
 return null;
 });addTearDown(api.close);
 await t.pumpWidget(app(JobPage(api:api,id:job)));await t.pumpAndSettle();
 expect(find.text('طريقة العمل: هجين'),findsOneWidget);expect(find.text('الخبرة: بدون خبرة'),findsOneWidget);
 expect(find.textContaining('قدّمت على هذه الوظيفة'),findsOneWidget);
 expect(t.widget<FilledButton>(find.widgetWithText(FilledButton,'تم التقديم')).onPressed,isNull);
 await t.tap(find.text('إزالة من المحفوظة'));await t.pumpAndSettle();
 expect(calls.last,'RemoveSavedJob');expect(find.text('حفظ الوظيفة'),findsOneWidget);
 });
 testWidgets('guest is led to sign in instead of a dead button',(t)async{
 size(t);final api=Fixture(AppRole.candidate,active:false,(op,p,q,b)async=>advert());addTearDown(api.close);
 await t.pumpWidget(app(JobPage(api:api,id:job)));await t.pumpAndSettle();
 await t.tap(find.text('سجّل الدخول للتقديم'));await t.pumpAndSettle();
 expect(find.byType(LoginPage),findsOneWidget);
 });
}
