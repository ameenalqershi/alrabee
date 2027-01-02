import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/admin_console.dart';

const sampleId='00000000-0000-4000-8000-000000000001';
class FixtureApi extends MobileApi {
 final Set<String> grants;
 final Future<dynamic> Function(String,Map<String,String>,Map<String,dynamic>,Json?) scenario;
 FixtureApi(this.grants,this.scenario,{AppRole role=AppRole.admin}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&grants.contains(permission);
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>scenario(id,path,query,body);
}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
void main(){
 test('dashboard requires all four server permissions and staff role',(){
 final yes=FixtureApi(dashboardPermissions.toSet(),(o,p,q,b)async=>null);
 final no=FixtureApi({'ReviewStaffing'},(o,p,q,b)async=>null);
 final public=FixtureApi(dashboardPermissions.toSet(),(o,p,q,b)async=>null,role:AppRole.employer);
 addTearDown(yes.close);addTearDown(no.close);addTearDown(public.close);
 expect(consoleAllowed(yes,'dashboard'),true);expect(consoleAllowed(no,'dashboard'),false);expect(consoleAllowed(public,'dashboard'),false);
 expect(consolePermissions('operations'),['ReadAudit']);
 });
 test('organization and report decisions respect policy and revision',(){
 expect(organizationTransitions('Pending'),['Verified','Suspended']);
 expect(organizationTransitions('Suspended'),['Pending']);
 expect(reportTransitions('Submitted'),['BeginReview','Dismiss']);expect(reportTransitions('Resolved'),isEmpty);
 expect(consoleDecision('organizationDecision',{'version':3,'status':'Pending'},'Verified',' Reason '),{'version':3,'status':'Verified','reason':'Reason'});
 expect(consoleDecision('reportDecision',{'revision':2,'status':'Review'},'Dismiss','Reason'),{'revision':2,'command':'Dismiss','reason':'Reason'});
 expect(()=>consoleDecision('reportDecision',{'revision':2,'status':'Submitted'},'Resolve','Reason'),throwsFormatException);
 expect(()=>consoleDecision('organizationDecision',{'version':3,'status':'Pending'},'Verified',''),throwsFormatException);
 });
 test('cursor comes from raw pages before filtering',(){
 final rows=List.generate(50,(i)=><String,dynamic>{'id':'row-$i','status':i==0?'Pending':'Verified'});
 expect(consoleRows('verification',rows).length,1);
 expect(consoleNext('verification',rows),{'after':'row-49'});
 expect(consoleNext('reports',{'next':sampleId}),{'after':sampleId});
 expect(consoleNext('audit',{'next':{'id':sampleId,'occurredAt':'2026-12-13T00:00:00Z'}}),{'beforeId':sampleId,'before':'2026-12-13T00:00:00Z'});
 });
 testWidgets('unauthorized role never reads audit list',(t)async{
 size(t);final api=FixtureApi({},(o,p,q,b)async=>fail('Unexpected call'));addTearDown(api.close);
 await t.pumpWidget(app(AdminConsolePage(api:api,kind:'audit')));await t.pumpAndSettle();
 expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);expect(find.byType(TextField),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('dashboard renders actual metric and removes sample data',(t)async{
 size(t);final api=FixtureApi(dashboardPermissions.toSet(),(o,p,q,b)async{
 expect(o,'ReadStaffDashboard');return {'asOf':'2026-12-13T00:00:00Z','staffing':{'total':17},'advertisements':{},'applications':{},'interviews':{}};
 });addTearDown(api.close);
 await t.pumpWidget(app(AdminConsolePage(api:api,kind:'dashboard')));await t.pumpAndSettle();
 expect(find.text('17'),findsOneWidget);expect(find.text('1,284'),findsNothing);expect(find.text('342'),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('report decision sends original revision and blocks retry on conflict',(t)async{
 size(t);final calls=<Json>[];
 final api=FixtureApi({'ReviewReports'},(o,p,q,b)async{
 expect(o,'DecideReport');expect(p,{'id':sampleId});calls.add(b!);throw const ApiFailure(409);
 });addTearDown(api.close);
 await t.pumpWidget(app(ConsoleDecisionPage(api:api,kind:'reportDecision',row:{'id':sampleId,'status':'Review','revision':4},command:'Resolve')));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Synthetic reason');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'حفظ القرار'));await t.pumpAndSettle();
 expect(calls.single,{'revision':4,'command':'Resolve','reason':'Synthetic reason'});
 expect(find.text('عودة لتحميل أحدث نسخة'),findsOneWidget);expect(find.widgetWithText(FilledButton,'حفظ القرار'),findsNothing);expect(t.takeException(),isNull);
 });
}
