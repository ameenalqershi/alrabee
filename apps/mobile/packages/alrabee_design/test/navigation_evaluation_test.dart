import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/integration/recruitment.dart';

const sample='00000000-0000-4000-8000-000000000001';
class Fixture extends MobileApi{
 bool active;final Set<String> grants;final List<Json> writes=[];
 Fixture(AppRole role,this.active,{this.grants=const {}}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>active;
 @override bool hasPermission(String permission)=>active&&role==AppRole.admin&&grants.contains(permission);
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 if(id=='ListStaffEvaluations')return <Json>[];
 if(id=='SaveStaffEvaluation'){
 writes.add(Map.of(body!));
 if(writes.length==1)throw const ApiFailure(0);
 return {'id':body['evaluationId'],'applicationRevision':body['revision'],'note':body['note']};
 }
 throw StateError('Unexpected operation');
 }
}
void viewport(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:Scaffold(body:child),builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void main(){
 test('root sections follow app role and authenticated state',(){
 final c=Fixture(AppRole.candidate,false),e=Fixture(AppRole.employer,false),a=Fixture(AppRole.admin,false);
 for(final api in [c,e,a])addTearDown(api.close);
 expect(roleSections(c),[MobileSection.browse,MobileSection.account]);
 expect(roleSections(e),[MobileSection.account]);expect(roleSections(a),[MobileSection.account]);
 c.active=true;e.active=true;a.active=true;
 expect(roleSections(c),[MobileSection.browse,MobileSection.applications,MobileSection.saved,MobileSection.account]);
 expect(roleSections(e),[MobileSection.staffing,MobileSection.account]);expect(roleSections(a),[MobileSection.administration,MobileSection.account]);
 });
 testWidgets('guest candidate can browse but account navigation has no private records',(t)async{
 viewport(t);final api=Fixture(AppRole.candidate,false);addTearDown(api.close);
 await t.pumpWidget(app(RoleHome(api:api)));await t.pumpAndSettle();
 expect(find.text('استكشاف الوظائف'),findsOneWidget);
 expect(find.text('الطلبات'),findsNothing);expect(find.text('المحفوظة'),findsNothing);
 await t.tap(find.text('حسابي'));await t.pumpAndSettle();
 expect(find.text('تسجيل الدخول'),findsOneWidget);expect(find.text('الملف الشخصي'),findsNothing);
 expect(t.takeException(),isNull);
 });
 testWidgets('staff navigation shows only granted sections',(t)async{
 viewport(t);final api=Fixture(AppRole.admin,true,grants:{'ReadAudit'});addTearDown(api.close);
 await t.pumpWidget(app(RoleHome(api:api)));await t.pumpAndSettle();
 expect(find.text('سجل التدقيق'),findsOneWidget);expect(find.text('البلاغات'),findsNothing);
 expect(find.text('طلبات الاحتياج الوظيفي'),findsNothing);expect(find.text('لوحة الإدارة'),findsNothing);
 expect(t.takeException(),isNull);
 });
 test('evaluation is a note on an eligible current revision only',(){
 expect(evaluationPayload({'revision':7,'status':'Review'},sample,' Note '),{'evaluationId':sample,'revision':7,'note':'Note'});
 expect(()=>evaluationPayload({'revision':7,'status':'Accepted'},sample,'Note'),throwsFormatException);
 expect(()=>evaluationPayload({'revision':7,'status':'Interview'},sample,' '),throwsFormatException);
 });
 testWidgets('evaluation retry retains identifier revision and note',(t)async{
 viewport(t);final api=Fixture(AppRole.admin,true,grants:{'ManageApplications'});addTearDown(api.close);
 await t.pumpWidget(app(StaffEvaluationsPage(api:api,jobId:sample,applicationId:sample,candidate:{'revision':3,'status':'Review'})));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Synthetic evaluation');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'حفظ التقييم'));await t.pumpAndSettle();
 expect(api.writes.length,1);
 await t.tap(find.widgetWithText(FilledButton,'إعادة إرسال التقييم نفسه'));await t.pumpAndSettle();
 expect(api.writes.length,2);expect(api.writes[0],api.writes[1]);expect(t.takeException(),isNull);
 });
}
