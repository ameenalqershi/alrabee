import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/account.dart';

const samplePassword='synthetic-example';
void main(){
 test('registration keeps role fixed and optional phone is contact only',(){
  final body=accountPayload(AccountMode.register,AppRole.candidate,email:'candidate@example.invalid',name:'اسم تجريبي',phone:'+967123456789',password:samplePassword);
  expect(body['accountKind'],'Candidate');expect(body['phoneNumber'],'+967123456789');
  final employer=accountPayload(AccountMode.register,AppRole.employer,email:'employer@example.invalid',name:'اسم تجريبي',password:samplePassword);
  expect(employer['accountKind'],'Employer');expect(employer.containsKey('phoneNumber'),false);expect(employer.containsKey('organizationId'),false);
  expect(()=>accountPayload(AccountMode.register,AppRole.admin,email:'staff@example.invalid',name:'اسم',password:samplePassword),throwsA(isA<ApiFailure>()));
 });
 test('confirmation and reset require independently entered final password and token',(){
  for(final mode in [AccountMode.confirm,AccountMode.reset]){
   expect(accountPayload(mode,AppRole.candidate,token:'sample-token',password:samplePassword),{'token':'sample-token','password':samplePassword});
   expect(()=>accountPayload(mode,AppRole.candidate,token:'sample-token',password:'short'),throwsFormatException);
   expect(()=>accountPayload(mode,AppRole.candidate,password:samplePassword),throwsFormatException);
  }
 });
 test('all five account operations serialize the contract paths and statuses',()async{
  final calls=<http.Request>[];
  final c=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{
   calls.add(r);
   final status=r.url.path.endsWith('/confirm-email')||r.url.path.endsWith('/complete')?204:202;
   return http.Response(status==204?'':'{}',status,headers:{'content-type':'application/json'});
  }));addTearDown(c.close);
  for(final m in AccountMode.values){
   await c.call(accountOperation(m),body:accountPayload(m,AppRole.candidate,email:'candidate@example.invalid',name:'اسم تجريبي',token:'sample-token',password:samplePassword));
  }
  expect(calls.map((r)=>r.url.path),['/api/v1/accounts/register','/api/v1/accounts/confirm-email','/api/v1/accounts/resend-verification','/api/v1/sessions/recovery/request','/api/v1/sessions/recovery/complete']);
  expect(calls.every((r)=>r.method=='POST'&&!r.headers.containsKey('Authorization')),true);
  expect(jsonDecode(utf8.decode(calls[1].bodyBytes)),{'token':'sample-token','password':samplePassword});
  expect(c.signedIn,false);
 });
 testWidgets('confirmation uses generated frame, token and matching final password', (t) async{
  t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;
  addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);
  final calls=<http.Request>[];
  final c=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{calls.add(r);return http.Response('',204);}));
  addTearDown(c.close);
  await t.pumpWidget(MaterialApp(home:AccountPage(api:c,mode:AccountMode.confirm)));
  await t.pumpAndSettle();
  final fields=find.byType(TextField);
  expect(fields,findsNWidgets(3));
  await t.enterText(fields.at(0),'sample-token');
  await t.enterText(fields.at(1),samplePassword);
  await t.enterText(fields.at(2),'different-password');
  final submit=find.widgetWithText(FilledButton,'تأكيد الحساب');
  await t.ensureVisible(submit);await t.tap(submit);await t.pumpAndSettle();
  expect(calls,isEmpty);
  await t.enterText(fields.at(2),samplePassword);
  await t.ensureVisible(submit);await t.tap(submit);await t.pumpAndSettle();
  expect(calls.length,1);expect(find.text('تم تأكيد الحساب. يمكنك تسجيل الدخول الآن.'),findsOneWidget);
  expect(c.signedIn,false);expect(t.takeException(),isNull);
 });
}
