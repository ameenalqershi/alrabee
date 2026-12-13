import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/recruitment.dart';

const job='00000000-0000-4000-8000-000000000001';
const application='00000000-0000-4000-8000-000000000002';
const interview='00000000-0000-4000-8000-000000000003';
const candidate={'applicationId':application,'candidateId':'00000000-0000-4000-8000-000000000004','displayName':'Synthetic candidate','city':null,'status':'Review','revision':7,'submittedAt':'2026-12-13T00:00:00Z'};
class FakeRecruitmentApi extends MobileApi{
 final Set<String> permissions;
 final Future<dynamic> Function(String,Map<String,String>,Map<String,dynamic>,Json?) scenario;
 FakeRecruitmentApi(AppRole role,this.permissions,this.scenario):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&permissions.contains(permission);
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>scenario(id,path,query,body);
}
void viewport(WidgetTester t){
 t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);
}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
void main(){
 test('candidate list uses exact status and cursor fields',(){
 expect(candidateQuery('Review',{'submittedAt':'2026-12-13T00:00:00Z','applicationId':application}),{'status':'Review','limit':'20','before':'2026-12-13T00:00:00Z','beforeId':application});
 });
 test('staff decisions mirror application lifecycle and revision',(){
 expect(staffApplicationCommands('Submitted'),['BeginReview']);
 expect(staffApplicationCommands('Review'),['MarkInterview','Reject']);
 expect(staffApplicationCommands('Interview'),['Accept','Reject']);
 for(final state in ['Accepted','Rejected','Withdrawn'])expect(staffApplicationCommands(state),isEmpty);
 expect(staffDecisionPayload(candidate,'MarkInterview','  Internal reason  '),{'revision':7,'command':'MarkInterview','reason':'Internal reason'});
 expect(()=>staffDecisionPayload(candidate,'Accept','Reason'),throwsFormatException);
 expect(()=>staffDecisionPayload(candidate,'Reject',''),throwsFormatException);
 });
 test('interview permissions, terminal application and time window',(){
 final now=DateTime.utc(2026,12,13,9);
 final row={'startsAt':'2026-12-13T10:00:00Z','durationMinutes':30,'status':'Invited'};
 expect(interviewCommands(AppRole.candidate,row,'Interview',now),['Confirm','Decline']);
 expect(interviewCommands(AppRole.employer,row,'Interview',now),isEmpty);
 expect(interviewCommands(AppRole.admin,row,'Interview',now),['Cancel']);
 expect(interviewCommands(AppRole.candidate,row,'Accepted',now),isEmpty);
 expect(interviewCommands(AppRole.candidate,row,'Interview',DateTime.utc(2026,12,13,10)),isEmpty);
 expect(interviewCommands(AppRole.admin,{...row,'status':'Confirmed'},'Interview',DateTime.utc(2026,12,13,10,30)),['Cancel','Complete']);
 });
 test('invite preserves explicit offset and rejects invalid duration and missing offset',(){
 final now=DateTime.utc(2026,12,13);
 Json make({String timestamp='2026-12-14T10:00:00+03:00',int minutes=30})=>invitePayload(id:interview,timestamp:timestamp,zone:'Asia/Aden',minutes:minutes,mode:'Remote',instructions:'Synthetic instructions',now:now);
 expect(make(),{'id':interview,'startsAt':'2026-12-14T10:00:00+03:00','durationMinutes':30,'timeZone':'Asia/Aden','mode':'Remote','instructions':'Synthetic instructions'});
 expect(()=>make(timestamp:'2026-12-14T10:00:00'),throwsFormatException);
 expect(()=>make(minutes:14),throwsFormatException);
 expect(()=>make(timestamp:'2026-12-12T10:00:00Z'),throwsFormatException);
 });
 testWidgets('staff without permission makes no candidate query',(t)async{
 viewport(t);final api=FakeRecruitmentApi(AppRole.admin,{},(id,p,q,b)async=>fail('Unexpected call'));addTearDown(api.close);
 await t.pumpWidget(app(StaffCandidatesPage(api:api,jobId:job)));await t.pumpAndSettle();
 expect(find.text('لا تملك صلاحية إدارة المرشحين'),findsOneWidget);
 expect(t.takeException(),isNull);
 });
 testWidgets('staff candidates render actual job scoped response',(t)async{
 viewport(t);final api=FakeRecruitmentApi(AppRole.admin,{'ManageApplications'},(id,p,q,b)async{
 expect(id,'ListStaffCandidates');expect(p,{'job':job});return {'items':[candidate],'next':null};
 });addTearDown(api.close);
 await t.pumpWidget(app(StaffCandidatesPage(api:api,jobId:job)));await t.pumpAndSettle();
 expect(find.text('Synthetic candidate'),findsOneWidget);expect(find.text('محمد أحمد · APP-1042'),findsNothing);
 expect(t.takeException(),isNull);
 });
 testWidgets('stale staff decision blocks duplicate submission',(t)async{
 viewport(t);final calls=<Json>[];
 final api=FakeRecruitmentApi(AppRole.admin,{'ManageApplications'},(id,p,q,b)async{
 expect(id,'DecideStaffApplication');expect(p,{'id':application});calls.add(b!);throw const ApiFailure(409);
 });addTearDown(api.close);
 await t.pumpWidget(app(StaffApplicationDecisionPage(api:api,candidate:candidate,applicationId:application,command:'Reject')));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Synthetic reason');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'حفظ القرار'));await t.pumpAndSettle();
 expect(calls.single,{'revision':7,'command':'Reject','reason':'Synthetic reason'});
 expect(find.text('عودة لتحميل أحدث نسخة'),findsOneWidget);
 expect(find.widgetWithText(FilledButton,'حفظ القرار'),findsNothing);
 expect(t.takeException(),isNull);
 });
 testWidgets('candidate reads interview and confirms current revision',(t)async{
 viewport(t);final writes=<Json>[];
 final future=DateTime.now().toUtc().add(const Duration(days:2)).toIso8601String();
 final api=FakeRecruitmentApi(AppRole.candidate,{},(id,p,q,b)async{
 if(id=='ReadCandidateInterviews')return [{'id':interview,'applicationId':application,'startsAt':future,'durationMinutes':30,'timeZone':'Asia/Aden','mode':'Remote','instructions':'Synthetic instructions','status':writes.isEmpty?'Invited':'Confirmed','revision':writes.isEmpty?2:3}];
 expect(id,'RespondInterview');expect(p,{'id':application,'interview':interview});writes.add(b!);return {'id':interview,'status':'Confirmed'};
 });addTearDown(api.close);
 await t.pumpWidget(app(InterviewPage(api:api,applicationId:application,applicationStatus:'Interview')));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(TextButton,'تأكيد الحضور'));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(TextButton,'تأكيد'));await t.pumpAndSettle();
 expect(writes.single,{'revision':2,'command':'Confirm'});
 expect(find.text('مؤكدة'),findsOneWidget);
 expect(t.takeException(),isNull);
 });
}
