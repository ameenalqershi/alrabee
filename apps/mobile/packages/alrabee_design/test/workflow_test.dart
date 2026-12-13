import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/integration/workflow.dart';

const id='00000000-0000-4000-8000-000000000001';
const secondId='00000000-0000-4000-8000-000000000002';
class CallRecord {
 final String operation;
 final Map<String,String> path;
 final Json? body;
 final Map<String,String> headers;
 CallRecord(this.operation,this.path,this.body,this.headers);
}
class ScenarioApi extends MobileApi {
 final Future<dynamic> Function(CallRecord) scenario;
 final List<CallRecord> calls=[];
 ScenarioApi(AppRole role,this.scenario):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&permission.isNotEmpty;
 @override Future<dynamic> call(String operation,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
  final record=CallRecord(operation,path,body,headers);
  calls.add(record);
  return scenario(record);
 }
}
void viewport(WidgetTester t){
 t.view.physicalSize=const Size(390,844);
 t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);
 addTearDown(t.view.resetDevicePixelRatio);
}
Widget frame(Widget child)=>MaterialApp(home:child,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
void main(){
 test('staffing commands follow exact server lifecycle by role',(){
  expect(workflowCommands(WorkflowKind.staffing,AppRole.employer,'NeedsInformation'),['Clarify','RequestCancellation']);
  expect(workflowCommands(WorkflowKind.staffing,AppRole.admin,'UnderReview'),['RequestInformation','Approve','Reject']);
  expect(workflowCommands(WorkflowKind.staffing,AppRole.admin,'CancellationRequested'),['Cancel','BeginReview']);
  for(final role in AppRole.values){expect(workflowCommands(WorkflowKind.staffing,role,'Cancelled'),isEmpty);}
  expect(workflowCommands(WorkflowKind.staffing,AppRole.candidate,'Submitted'),isEmpty);
 });
 test('only staff may publish or close according to lifecycle',(){
  expect(workflowCommands(WorkflowKind.job,AppRole.employer,'Pending'),isEmpty);
  expect(workflowCommands(WorkflowKind.job,AppRole.admin,'Draft'),['SubmitForPublication','Close']);
  expect(workflowCommands(WorkflowKind.job,AppRole.admin,'Pending'),['Publish','Reject','Close']);
  expect(workflowCommands(WorkflowKind.job,AppRole.admin,'Published'),['Close']);
  expect(commandPermission(WorkflowKind.job,'Publish'),'PublishJob');
  expect(commandPermission(WorkflowKind.job,'Close'),'CloseJob');
 });
 test('withdraw only available for candidate nonterminal state',(){
  expect(workflowCommands(WorkflowKind.application,AppRole.candidate,'Interview'),['Withdraw']);
  expect(workflowCommands(WorkflowKind.application,AppRole.candidate,'Accepted'),isEmpty);
  expect(workflowCommands(WorkflowKind.application,AppRole.employer,'Submitted'),isEmpty);
  expect(transitionPayload(WorkflowKind.application,{'revision':7},'Withdraw',''),{'revision':7});
 });
 test('payload preserves revision, rejects missing reason or clarification details',(){
  expect(transitionPayload(WorkflowKind.staffing,{'revision':3},'Approve','  verified  '),{'revision':3,'command':'Approve','reason':'verified'});
  expect(()=>transitionPayload(WorkflowKind.staffing,{'revision':3},'Clarify','reason'),throwsFormatException);
  expect(()=>transitionPayload(WorkflowKind.job,{'revision':3},'Close','  '),throwsFormatException);
  expect(()=>transitionPayload(WorkflowKind.application,{},'Withdraw',''),throwsFormatException);
  expect(workflowOperation(WorkflowKind.staffing,AppRole.employer),'ChangeEmployerStaffing');
  expect(workflowOperation(WorkflowKind.staffing,AppRole.admin),'DecideStaffing');
 });
 testWidgets('withdraw submits current revision and closes only on success',(t)async{
  viewport(t);
  final api=ScenarioApi(AppRole.candidate,(r)async=>{'id':id,'status':'Withdrawn','revision':8});
  addTearDown(api.close);
  await t.pumpWidget(frame(TransitionPage(api:api,id:id,kind:WorkflowKind.application,command:'Withdraw',snapshot:{'revision':7})));
  await t.pumpAndSettle();
  await t.tap(find.widgetWithText(FilledButton,'تأكيد الإجراء'));
  await t.pumpAndSettle();
  expect(api.calls.single.operation,'WithdrawCandidateApplication');
  expect(api.calls.single.path,{'id':id});
  expect(api.calls.single.body,{'revision':7});
  expect(t.takeException(),isNull);
 });
 testWidgets('409 prevents repeating a stale transition',(t)async{
  viewport(t);
  final api=ScenarioApi(AppRole.candidate,(r)async=>throw const ApiFailure(409));
  addTearDown(api.close);
  await t.pumpWidget(frame(TransitionPage(api:api,id:id,kind:WorkflowKind.application,command:'Withdraw',snapshot:{'revision':7})));
  await t.pumpAndSettle();
  await t.tap(find.widgetWithText(FilledButton,'تأكيد الإجراء'));await t.pumpAndSettle();
  expect(find.text('تغيرت البيانات. أعد تحميلها قبل المحاولة'),findsOneWidget);
  expect(find.widgetWithText(FilledButton,'تأكيد الإجراء'),findsNothing);
  expect(find.widgetWithText(FilledButton,'العودة لتحميل أحدث نسخة'),findsOneWidget);
  expect(api.calls.length,1);
  expect(t.takeException(),isNull);
 });
 testWidgets('application selects only clean CV and does not send until explicit consent',(t)async{
  viewport(t);
  final api=ScenarioApi(AppRole.candidate,(r)async{
   if(r.operation=='ListCandidateCvs')return [{'id':id,'name':'approved.pdf','status':'Clean'},{'id':secondId,'name':'pending.pdf','status':'Quarantined'}];
   if(r.operation=='SubmitApplication')return {'id':secondId,'jobId':id};
   throw StateError('Unexpected operation');
  });
  addTearDown(api.close);
  await t.pumpWidget(frame(ApplyPage(api:api,jobId:id)));await t.pumpAndSettle();
  expect(find.text('pending.pdf'),findsNothing);
  await t.tap(find.text('approved.pdf'));await t.pumpAndSettle();
  final button=find.widgetWithText(FilledButton,'إرسال الطلب');
  expect(t.widget<FilledButton>(button).onPressed,isNull);
  await t.tap(find.byType(CheckboxListTile));await t.pumpAndSettle();
  await t.ensureVisible(button);await t.tap(button);await t.pumpAndSettle();
  expect(api.calls.last.operation,'SubmitApplication');
  expect(api.calls.last.body?['documentId'],id);
  expect(api.calls.last.body?['consentVersion'],'cv-sharing-v1');
  expect(find.text('تم إرسال طلبك بنجاح'),findsOneWidget);
  expect(t.takeException(),isNull);
 });
 testWidgets('profile update retains unedited collections and version',(t)async{
  viewport(t);
  final source=<String,dynamic>{'version':4,'displayName':'اسم الاختبار','headline':'مسمى','city':'مدينة','summary':'نبذة','experience':[],'education':[],'skills':['Dart'],'preferences':{'remote':true}};
  final api=ScenarioApi(AppRole.candidate,(r)async=>r.operation=='ReadCandidateProfile'?source:{...source,...r.body!,'version':5});
  addTearDown(api.close);
  await t.pumpWidget(frame(ProfilePage(api:api)));await t.pumpAndSettle();
  await t.enterText(find.byType(TextField).first,'اسم محدث');await t.pump();
  final button=find.widgetWithText(FilledButton,'حفظ التعديلات');
  await t.ensureVisible(button);await t.tap(button);await t.pumpAndSettle();
  expect(api.calls.last.operation,'UpdateCandidateProfile');
  expect(api.calls.last.body?['version'],4);
  expect(api.calls.last.body?['skills'],['Dart']);
  expect(api.calls.last.body?['displayName'],'اسم محدث');
  expect(t.takeException(),isNull);
 });
}
