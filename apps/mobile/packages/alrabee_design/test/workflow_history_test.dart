import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/workflow_history.dart';

const id='00000000-0000-4000-8000-000000000001';
const org='00000000-0000-4000-8000-000000000002';
class Fixture extends MobileApi{
 final bool active;final Set<String> grants;
 final List<(String,Map<String,String>,Map<String,dynamic>)> calls=[];
 final Future<dynamic> Function(String,Map<String,String>,Map<String,dynamic>) scenario;
 Fixture(AppRole role,this.scenario,{this.active=true,this.grants=const {}}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>active;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&active&&grants.contains(permission);
 @override Future<dynamic> call(String op,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 calls.add((op,Map.of(path),Map.of(query)));return scenario(op,path,query);
 }
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
Json event()=>{'fromStatus':'Submitted','toStatus':'Review','occurredAt':'2026-12-15T00:00:00Z','revision':1,'reason':'Internal fixture note','actorUserId':id};
Json dashboard()=>{'asOf':'2026-12-15T00:00:00Z','staffing':{for(final k in employerMetricLabels.keys)k:0,'privateMetric':100}};
void main(){
 test('candidate projection never exposes staff-only reason or actor',(){
 final d=historyProjection(HistoryKind.candidateApplication,event());
 expect(d.keys.toSet(),{'fromStatus','toStatus','occurredAt','revision'});
 expect(historyProjection(HistoryKind.staffing,event())['reason'],'Internal fixture note');
 });
 test('job history grants match server read grants',(){
 for(final grant in jobReadGrants){
 final api=Fixture(AppRole.admin,(o,p,q)async=>null,grants:{grant});addTearDown(api.close);
 expect(historyAllowed(api,HistoryKind.job),true);
 expect(historyAllowed(api,HistoryKind.staffing),false);
 }
 final api=Fixture(AppRole.admin,(o,p,q)async=>null,grants:{'ManageApplications'});addTearDown(api.close);
 expect(historyAllowed(api,HistoryKind.job),false);
 });
 testWidgets('candidate history uses own endpoint and ignores unexpected private fields',(t)async{
 size(t);final api=Fixture(AppRole.candidate,(o,p,q)async{expect(o,'HistoryCandidateApplication');expect(p,{'id':id});return [event()];});addTearDown(api.close);
 await t.pumpWidget(app(WorkflowHistoryPage(api:api,id:id,kind:HistoryKind.candidateApplication)));await t.pumpAndSettle();
 expect(api.calls.length,1);expect(find.textContaining('Internal fixture note'),findsNothing);
 expect(find.text('الإصدار: 1'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('employer cannot open staff history',(t)async{
 size(t);final api=Fixture(AppRole.employer,(o,p,q)async=>fail('Unexpected operation'));addTearDown(api.close);
 await t.pumpWidget(app(WorkflowHistoryPage(api:api,id:id,kind:HistoryKind.staffing)));await t.pumpAndSettle();
 expect(api.calls,isEmpty);expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);
 });
 test('dashboard projection accepts real zeros and rejects incomplete counts',(){
 expect(employerDashboardProjection(dashboard())['staffing']['total'],0);
 expect(employerDashboardProjection(dashboard())['staffing'].containsKey('privateMetric'),false);
 expect(()=>employerDashboardProjection({'asOf':'2026-12-15T00:00:00Z','staffing':{}}),throwsFormatException);
 });
 testWidgets('employer dashboard filters only returned organizations',(t)async{
 size(t);final api=Fixture(AppRole.employer,(o,p,q)async{
 if(o=='ListEmployerOrganizations')return [{'id':org,'name':'Fixture organization'}];
 expect(o,'ReadEmployerDashboard');return dashboard();
 });addTearDown(api.close);
 await t.pumpWidget(app(EmployerDashboardPage(api:api)));await t.pumpAndSettle();
 expect(api.calls.last.$3,isEmpty);
 await t.tap(find.byType(DropdownButtonFormField<String>));await t.pumpAndSettle();
 await t.tap(find.text('Fixture organization').last);await t.pumpAndSettle();
 expect(api.calls.last.$3,{'organization':org});expect(t.takeException(),isNull);
 });
}
