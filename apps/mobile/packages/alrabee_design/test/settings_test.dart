import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/settings.dart';

const fixtureId='00000000-0000-4000-8000-000000000001';
const otherId='00000000-0000-4000-8000-000000000002';
class SettingsFixture extends MobileApi {
 final Future<dynamic> Function(String, Map<String,String>,Json?) scenario;
 SettingsFixture(this.scenario,{AppRole role=AppRole.candidate}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>scenario(id,path,body);
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget frame(Widget child)=>MaterialApp(home:child,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
void main(){
 test('report category and description conform to contract',(){
  expect(reportPayload(fixtureId,'Other','  Example report  '),{'reportId':fixtureId,'category':'Other','description':'Example report'});
  expect(()=>reportPayload(fixtureId,'Unknown','Example'),throwsFormatException);
  expect(()=>reportPayload(fixtureId,'Other',' '),throwsFormatException);
  expect(()=>reportPayload(fixtureId,'Other',List.filled(2001,'x').join()),throwsFormatException);
  expect(validReceiptId(fixtureId),true);expect(validReceiptId('wrong'),false);
 });
 testWidgets('preferences save only the supported server switch',(t)async{
 size(t);final calls=<Json>[];
 final api=SettingsFixture((op,path,body)async{
 if(op=='ReadNotificationPreferences')return {'applicationStatusUpdates':true};
 expect(op,'SaveNotificationPreferences');calls.add(body!);return null;
 });addTearDown(api.close);
 await t.pumpWidget(frame(NotificationPreferencesPage(api:api)));await t.pumpAndSettle();
 expect(find.byType(SwitchListTile),findsOneWidget);
 await t.tap(find.byType(SwitchListTile));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(FilledButton,'حفظ التفضيلات'));await t.pumpAndSettle();
 expect(calls.single,{'applicationStatusUpdates':false});expect(find.text('تم حفظ التفضيلات'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('report retains ID and description on retry and verifies receipt',(t)async{
 size(t);final calls=<Json>[];
 final api=SettingsFixture((op,path,body)async{
 expect(op,'SubmitJobReport');expect(path,{'job':fixtureId});calls.add(Map.of(body!));
 if(calls.length==1)throw const ApiFailure(0);
 return {'id':body['reportId'],'jobId':fixtureId,'status':'Submitted'};
 });addTearDown(api.close);
 await t.pumpWidget(frame(JobReportPage(api:api,jobId:fixtureId)));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Example report');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'إرسال البلاغ'));await t.pumpAndSettle();
 expect(calls.length,1);expect(t.widget<TextField>(find.byType(TextField)).enabled,false);
 await t.tap(find.widgetWithText(FilledButton,'إعادة إرسال البلاغ نفسه'));await t.pumpAndSettle();
 expect(calls.length,2);expect(calls[0],calls[1]);expect(find.text('تم استلام البلاغ'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('erasure requires explicit confirmation and displays request receipt only',(t)async{
 size(t);final calls=<Json>[];
 final api=SettingsFixture((op,path,body)async{
 expect(op,'RequestErasure');calls.add(Map.of(body!));
 return {'id':body['requestId'],'status':'Pending','revision':0};
 });addTearDown(api.close);
 await t.pumpWidget(frame(PrivacyPage(api:api)));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(OutlinedButton,'طلب محو الحساب'));await t.pumpAndSettle();
 expect(calls,isEmpty);
 await t.tap(find.widgetWithText(TextButton,'إلغاء'));await t.pumpAndSettle();
 expect(calls,isEmpty);
 await t.tap(find.widgetWithText(OutlinedButton,'طلب محو الحساب'));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(FilledButton,'إرسال طلب المراجعة'));await t.pumpAndSettle();
 expect(calls.length,1);expect(validReceiptId(calls.single['requestId']),true);
 expect(find.text('قيد المراجعة'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('public session list labels actual current and revokes selected other session',(t)async{
 size(t);final revoked=<String>[];
 final api=SettingsFixture((op,path,body)async{
 if(op=='GetCurrentPublicSession')return {'sessionId':fixtureId,'expiresAt':'2027-01-01T00:00:00Z'};
 if(op=='ListPublicSessions')return [{'sessionId':fixtureId,'expiresAt':'2027-01-01T00:00:00Z'},if(revoked.isEmpty){'sessionId':otherId,'expiresAt':'2027-01-01T00:00:00Z'}];
 expect(op,'RevokePublicSession');revoked.add(path['sessionId']!);return null;
 });addTearDown(api.close);
 await t.pumpWidget(frame(SessionsPage(api:api)));await t.pumpAndSettle();
 expect(find.text('الجلسة الحالية'),findsOneWidget);expect(find.text('جلسة أخرى'),findsOneWidget);
 await t.tap(find.widgetWithText(TextButton,'إنهاء').last);await t.pumpAndSettle();expect(revoked,isEmpty);
 await t.tap(find.widgetWithText(FilledButton,'تأكيد'));await t.pumpAndSettle();
 expect(revoked,[otherId]);expect(find.text('جلسة أخرى'),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('staff session screen uses staff scope without public revocation',(t)async{
 size(t);final calls=<String>[];
 final api=SettingsFixture((op,path,body)async{calls.add(op);return {'sessionId':fixtureId,'expiresAt':'2027-01-01T00:00:00Z'};},role:AppRole.admin);addTearDown(api.close);
 await t.pumpWidget(frame(SessionsPage(api:api)));await t.pumpAndSettle();
 expect(calls,['GetCurrentStaffSession']);expect(find.widgetWithText(TextButton,'إنهاء'),findsNothing);expect(t.takeException(),isNull);
 });
}
