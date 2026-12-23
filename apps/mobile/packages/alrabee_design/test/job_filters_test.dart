import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/job_filters.dart';
import 'package:alrabee_design/integration/live_app.dart';

const id='00000000-0000-4000-8000-000000000001';
const other='00000000-0000-4000-8000-000000000002';
const stamp='2026-12-13T00:00:00Z';
const row={'id':id,'title':'Example job','city':'مدينة اختبار','employmentType':'FullTime','workMode':'Remote'};
http.Response reply(Object data)=>http.Response.bytes(utf8.encode(jsonEncode(data)),200,headers:{'content-type':'application/json'});
void viewport(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
void main(){
 test('filter text validates count, length and explicit zero years',(){
 expect(searchTags('صنعاء، عدن, صنعاء'),['صنعاء','عدن']);
 expect(()=>searchTags(List.generate(11,(i)=>'Tag$i').join(',')),throwsFormatException);
 expect(()=>searchTags(List.filled(121,'x').join()),throwsFormatException);
 expect(searchExperience('0'),0);expect(searchExperience(''),isNull);
 expect(()=>searchExperience('51'),throwsFormatException);
 });
 test('filter values are frozen and count is consistent',(){
 final cities=['A'];final f=JobFilters(cities:cities,modes:['Remote'],experienceYears:0);
 cities.add('B');expect(f.cities,['A']);expect(f.count,3);
 expect(()=>f.cities.add('C'),throwsUnsupportedError);
 });
 test('all contract filters use repeated query parameters and cursor',()async{
 final calls=<Uri>[];
 final api=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{calls.add(r.url);return reply({'items':[],'next':null});}));addTearDown(api.close);
 await api.jobs(term:'مهندس',cities:['صنعاء','عدن'],categories:['تقنية','إدارة'],employment:['FullTime','PartTime'],modes:['Remote','Hybrid'],experienceYears:0,publishedSince:stamp,cursor:{'publishedAt':stamp,'id':id});
 final u=calls.single;expect(u.queryParametersAll['city'],['صنعاء','عدن']);expect(u.queryParametersAll['category'],['تقنية','إدارة']);expect(u.queryParametersAll['employmentType'],['FullTime','PartTime']);expect(u.queryParametersAll['workMode'],['Remote','Hybrid']);expect(u.queryParameters['experienceYears'],'0');expect(u.queryParameters['publishedSince'],stamp);expect(u.queryParameters['beforePublishedAt'],stamp);expect(u.queryParameters['beforeId'],id);
 });
 testWidgets('pagination keeps applied filters and term even after editing the draft search',(t)async{
 viewport(t);final calls=<Uri>[];
 final api=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{
 calls.add(r.url);
 if(calls.length==1)return reply({'items':[],'next':null});
 if(r.url.queryParameters.containsKey('beforeId'))return reply({'items':[row,{...row,'id':other,'title':'Second job'}],'next':null});
 return reply({'items':[row],'next':{'publishedAt':stamp,'id':id}});
 }));addTearDown(api.close);
 await t.pumpWidget(MaterialApp(home:JobsPage(api:api)));await t.pumpAndSettle();
 await t.enterText(find.byKey(const Key('search')),'مهندس');await t.tap(find.text('تصفية (0)'));await t.pumpAndSettle();
 await t.enterText(find.widgetWithText(TextField,'المدن (افصل بفاصلة)'),'صنعاء، عدن');
 await t.tap(find.widgetWithText(FilledButton,'تطبيق'));await t.pumpAndSettle();
 expect(calls.last.queryParametersAll['city'],['صنعاء','عدن']);expect(calls.last.queryParameters['q'],'مهندس');
 await t.enterText(find.byKey(const Key('search')),'محاسب');await t.pump();
 final more=find.widgetWithText(OutlinedButton,'عرض المزيد');await t.ensureVisible(more);await t.tap(more);await t.pumpAndSettle();
 expect(calls.last.queryParameters['q'],'مهندس');expect(calls.last.queryParametersAll['city'],['صنعاء','عدن']);expect(calls.last.queryParameters['beforeId'],id);
 expect(find.text('Example job'),findsOneWidget);expect(find.text('Second job'),findsOneWidget);
 expect(t.takeException(),isNull);
 });
}
