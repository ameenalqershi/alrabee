import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/integration/figma_bindings.dart';
import 'package:alrabee_design/candidate.dart';
import 'package:alrabee_design/admin.dart';

void viewport(WidgetTester t){
 t.view.physicalSize=const Size(390,844);
 t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);
 addTearDown(t.view.resetDevicePixelRatio);
}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
http.Response page(List<dynamic> rows)=>http.Response.bytes(utf8.encode(jsonEncode({'items':rows,'next':null})),200,headers:{'content-type':'application/json'});
void main(){
 test('owner decisions hide company directory and standalone MFA',(){
  expect(visibleDesigns(candidateScreens).map((d)=>d.id),isNot(contains('C14')));
  expect(visibleDesigns(candidateScreens).map((d)=>d.id),isNot(contains('C15')));
  expect(visibleDesigns(adminScreens).map((d)=>d.id),isNot(contains('A25')));
  expect(candidateScreens.length,36);
  expect(adminScreens.length,52);
 });
 testWidgets('generated job card uses API payload rather than fixture company',(t)async{
  viewport(t);
  final calls=<Uri>[];
  final c=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{
   calls.add(r.url);
   return page([{'id':'00000000-0000-4000-8000-000000000001','title':'وظيفة اختبار حية','city':'صنعاء','employmentType':'FullTime','workMode':'Remote'}]);
  }));
  addTearDown(c.close);
  await t.pumpWidget(app(JobsPage(api:c)));
  await t.pumpAndSettle();
  expect(find.byType(FigmaJobCard),findsOneWidget);
  expect(find.text('وظيفة اختبار حية'),findsOneWidget);
  expect(find.text(confidential),findsOneWidget);
  expect(find.text('شركة آفاق التقنية'),findsNothing);
  expect(calls.single.path,'/api/v1/jobs');
  expect(t.takeException(),isNull);
 });
 testWidgets('empty response has no fabricated jobs',(t)async{
  viewport(t);
  final c=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async=>page([])));
  addTearDown(c.close);
  await t.pumpWidget(app(JobsPage(api:c,isHome:true)));
  await t.pumpAndSettle();
  expect(find.text('لا توجد نتائج'),findsOneWidget);
  expect(find.byType(FigmaJobCard),findsNothing);
  expect(t.takeException(),isNull);
 });
 testWidgets('staff login combines all three input fields on generated frame',(t)async{
  viewport(t);
  final c=MobileApi(Uri.parse('https://example.invalid'),AppRole.admin,client:MockClient((r)async=>http.Response('',500)));
  addTearDown(c.close);
  await t.pumpWidget(app(LoginPage(api:c)));
  await t.pumpAndSettle();
  expect(find.byKey(const Key('email')),findsOneWidget);
  expect(find.byKey(const Key('password')),findsOneWidget);
  expect(find.byKey(const Key('mfa')),findsOneWidget);
  expect(find.widgetWithText(FilledButton,'تسجيل الدخول'),findsOneWidget);
  expect(t.takeException(),isNull);
 });
}
