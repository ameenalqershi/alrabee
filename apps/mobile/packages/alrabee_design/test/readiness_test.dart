import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/readiness.dart';

class Fixture extends MobileApi{
 final bool active; final Set<String> grants; final List<String> calls=[];
 Fixture(AppRole role,this.active,{this.grants=const {}}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>active;
 @override bool hasPermission(String permission)=>active&&role==AppRole.admin&&grants.contains(permission);
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 calls.add(id);
 if(id=='GetCurrentStaffSession')return {'permissions':['ReadAudit']};
 if(id=='GetServiceInfo')return {'name':'Synthetic service','version':'test-version','utcTime':'2026-12-15T00:00:00Z'};
 throw StateError('Unexpected operation');
 }
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void main(){
 test('only recognized server permission values are displayed',(){
 expect(currentGrants({'permissions':['ReadAudit','ReadAudit']}),['ReadAudit']);
 expect(()=>currentGrants({'permissions':['Invented']}),throwsFormatException);
 expect(()=>currentGrants({}),throwsFormatException);
 });
 testWidgets('staff grants show actual own session without editable target grants',(t)async{
 size(t);final api=Fixture(AppRole.admin,true);addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'permissions')));await t.pumpAndSettle();
 expect(api.calls,['GetCurrentStaffSession']);expect(find.text('قراءة التدقيق'),findsOneWidget);expect(find.text('Super Admin'),findsNothing);
 expect(find.byType(Checkbox),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('public role cannot read administrative grants',(t)async{
 size(t);final api=Fixture(AppRole.candidate,true);addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'permissions')));await t.pumpAndSettle();
 expect(api.calls,isEmpty);expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);
 });
 testWidgets('platform only displays actual service metadata',(t)async{
 size(t);final api=Fixture(AppRole.admin,true);addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'platform')));await t.pumpAndSettle();
 expect(api.calls,['GetServiceInfo']);expect(find.text('Synthetic service'),findsOneWidget);expect(find.text('حفظ الإعدادات'),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('retired provisioning placeholder is no longer reachable',(t)async{
 size(t);final api=Fixture(AppRole.admin,true,grants:{'ManageStaff'});addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'staffEnrollment')));await t.pumpAndSettle();
 expect(api.calls,isEmpty);expect(find.byType(TextField),findsNothing);expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('candidate help is searchable local content without support submission',(t)async{
 size(t);final api=Fixture(AppRole.candidate,false);addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'help')));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'الدعم');await t.pumpAndSettle();
 expect(find.text('كيف أتواصل مع الدعم؟'),findsOneWidget);
 await t.tap(find.text('كيف أتواصل مع الدعم؟'));await t.pumpAndSettle();
 expect(find.textContaining('لا يرسل هذا المركز'),findsOneWidget);expect(api.calls,isEmpty);expect(t.takeException(),isNull);
 });
 testWidgets('privacy summary is explicitly not approved legal policy',(t)async{
 size(t);final api=Fixture(AppRole.candidate,false);addTearDown(api.close);
 await t.pumpWidget(app(ReadinessPage(api:api,kind:'privacyInfo')));await t.pumpAndSettle();
 expect(find.textContaining('ليس نص الشروط'),findsOneWidget);expect(find.byType(Checkbox),findsNothing);expect(api.calls,isEmpty);
 });
}
