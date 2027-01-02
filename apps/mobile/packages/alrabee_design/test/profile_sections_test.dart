import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/profile_sections.dart';
import 'package:alrabee_design/integration/workflow.dart';
final today=DateTime(2026,12,13);
Json entry({String kind='experience',String start='2022-01-01',String end='2023-01-01'})=>profileEntry(kind,organization:' Example ',title:' Example title ',start:start,end:end,description:'Details',today:today);
class ProfileFixture extends MobileApi{
 final Json source={'version':4,'displayName':'Example','headline':'Developer','city':'Example city','summary':'Summary','experience':[{'employer':'Example','title':'Example title','start':'2022-01-01','end':null,'description':null}],'education':[],'skills':['Dart'],'preferences':{'remote':true,'workMode':null}};
 final writes=<Json>[];
 ProfileFixture():super(Uri.parse('https://example.invalid'),AppRole.candidate);
 @override bool get signedIn=>true;
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 if(id=='ReadCandidateProfile')return source;
 expect(id,'UpdateCandidateProfile');writes.add(Map.of(body!));return {...source,...body,'version':5};
 }
}
void viewport(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget frame(Widget child)=>MaterialApp(home:child,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
void main(){
 test('experience and education match exact fields, open end supported',(){
 expect(entry(end:''),{'employer':'Example','title':'Example title','start':'2022-01-01','end':null,'description':'Details'});
 expect(entry(kind:'education'),{'institution':'Example','qualification':'Example title','start':'2022-01-01','end':'2023-01-01'});
 });
 test('date validation rejects impossible dates, reversed ranges and future dates',(){
 for(final start in ['1899-12-31','2025-02-30','2027-01-01','2022-1-01'])expect(()=>entry(start:start),throwsFormatException);
 expect(()=>entry(start:'2023-01-01',end:'2022-01-01'),throwsFormatException);
 expect(()=>entry(end:'2027-01-01'),throwsFormatException);
 });
 test('skills preserve Unicode and reject duplicates and collection overflow',(){
 expect(profileSkills('Dart، C#\nبرمجة'),['Dart','C#','برمجة']);
 expect(()=>profileSkills('Dart، dart'),throwsFormatException);
 expect(()=>profileSkills(List.generate(51,(i)=>'Skill$i').join(',')),throwsFormatException);
 expect(()=>profileSkills(List.filled(81,'x').join()),throwsFormatException);
 });
 test('work mode explicit, never inferred from legacy remote flag',(){
 Json prefs(String? mode,bool changed)=>profilePreferences({'remote':true},title:'Developer',city:'',employment:null,mode:mode,changedMode:changed);
 expect(prefs(null,false)['remote'],true);expect(prefs(null,false)['workMode'],isNull);
 expect(prefs('Hybrid',true)['remote'],false);expect(prefs('Remote',true)['remote'],true);
 expect(prefs(null,true)['remote'],false);
 });
 testWidgets('skills draft changes are persisted only with parent save and original revision',(t)async{
 viewport(t);final api=ProfileFixture();addTearDown(api.close);
 await t.pumpWidget(frame(ProfilePage(api:api)));await t.pumpAndSettle();
 final skills=find.widgetWithText(TextButton,'المهارات وتفضيلات العمل');
 await t.drag(find.byType(ListView),const Offset(0,-600));await t.pumpAndSettle();
 await t.tap(skills);await t.pumpAndSettle();
 await t.enterText(find.byType(TextField).first,'Dart، Flutter');await t.pump();
 final accept=find.widgetWithText(FilledButton,'اعتماد المسودة');await t.ensureVisible(accept);await t.tap(accept);await t.pumpAndSettle();
 expect(api.writes,isEmpty);
 final save=find.widgetWithText(FilledButton,'حفظ التعديلات');await t.ensureVisible(save);await t.tap(save);await t.pumpAndSettle();
 expect(api.writes.single['version'],4);
 expect(api.writes.single['skills'],['Dart','Flutter']);
 expect(api.writes.single['experience'],api.source['experience']);
 expect(api.writes.single['preferences']['workMode'],isNull);
 expect(api.writes.single['preferences']['remote'],true);
 expect(t.takeException(),isNull);
 });
 testWidgets('education editor displays source data and refuses missing date',(t)async{
 viewport(t);
 await t.pumpWidget(frame(const ProfileEntryEditor(kind:'education')));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField).at(0),'Example qualification');
 await t.enterText(find.byType(TextField).at(1),'Example institution');await t.pump();
 final save=find.widgetWithText(FilledButton,'حفظ المؤهل');await t.ensureVisible(save);await t.tap(save);await t.pumpAndSettle();
 expect(find.textContaining('تحقق من الحقول والتواريخ'),findsOneWidget);
 expect(t.takeException(),isNull);
 });
}
