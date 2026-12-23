import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/interview_queue.dart';

const application='00000000-0000-4000-8000-000000000001';
const interview='00000000-0000-4000-8000-000000000002';
class Fixture extends MobileApi{
 final Set<String> grants;final List<String> calls=[];
 final Future<dynamic> Function(String,Map<String,String>,Map<String,dynamic>) scenario;
 Fixture(AppRole role,this.grants,this.scenario):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&grants.contains(permission);
 @override Future<dynamic> call(String op,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 calls.add(op);return scenario(op,path,query);
 }
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
Json row(String id)=>{'id':id,'applicationId':application,'status':'Invited','startsAt':'2027-01-01T10:00:00Z','timeZone':'Asia/Aden'};
void main(){
 test('queue filter and raw 50-row cursor match contract',(){
 expect(interviewQueueQuery('Confirmed',interview),{'status':'Confirmed','after':interview});
 expect(interviewQueueQuery(null,null),isEmpty);
 expect(()=>interviewQueueQuery('Unknown',null),throwsFormatException);
 expect(interviewQueueNext(List.generate(49,(i)=>row('row-$i'))),isNull);
 expect(interviewQueueNext(List.generate(50,(i)=>row('row-$i'))),'row-49');
 });
 testWidgets('queue requires coordinator permission and never requests data for employer',(t)async{
 size(t);final api=Fixture(AppRole.employer,{'CoordinateInterviews'},(o,p,q)async=>fail('Unexpected call'));addTearDown(api.close);
 await t.pumpWidget(app(InterviewQueuePage(api:api)));await t.pumpAndSettle();
 expect(api.calls,isEmpty);expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);
 });
 testWidgets('coordinator can filter queue and view history without application management grant',(t)async{
 size(t);final queries=<Map<String,dynamic>>[];
 final api=Fixture(AppRole.admin,{'CoordinateInterviews'},(o,p,q)async{
 if(o=='ReadInterviewQueue'){queries.add(Map.of(q));return [row(interview)];}
 expect(o,'ReadStaffInterviewHistory');expect(p,{'id':application,'interview':interview});
 return [{'status':'Invited','revision':1,'actorRole':'Staff','occurredAt':'2026-12-15T00:00:00Z'}];
 });addTearDown(api.close);
 await t.pumpWidget(app(InterviewQueuePage(api:api)));await t.pumpAndSettle();
 expect(queries.single,isEmpty);expect(find.text('إدارة مقابلات الطلب'),findsNothing);
 await t.tap(find.byType(DropdownButtonFormField<String>));await t.pumpAndSettle();
 await t.tap(find.text('مؤكدة').last);await t.pumpAndSettle();
 expect(queries.last,{'status':'Confirmed'});
 await t.tap(find.widgetWithText(TextButton,'سجل المقابلة'));await t.pumpAndSettle();
 expect(find.text('#1'),findsOneWidget);expect(api.calls.last,'ReadStaffInterviewHistory');expect(t.takeException(),isNull);
 });
 testWidgets('candidate history uses candidate endpoint only',(t)async{
 size(t);final api=Fixture(AppRole.candidate,{},(o,p,q)async{
 expect(o,'ReadCandidateInterviewHistory');expect(p,{'id':application,'interview':interview});
 return [{'status':'Confirmed','revision':2,'actorRole':'Candidate','occurredAt':'2026-12-15T00:00:00Z'}];
 });addTearDown(api.close);
 await t.pumpWidget(app(InterviewHistoryPage(api:api,applicationId:application,interviewId:interview)));await t.pumpAndSettle();
 expect(find.text('مؤكدة'),findsOneWidget);expect(find.text('#2'),findsOneWidget);expect(t.takeException(),isNull);
 });
}
