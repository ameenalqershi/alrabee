import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';

class SessionFixture extends MobileApi {
 final changes=StreamController<SessionChange>.broadcast();
 bool active=true;
 SessionFixture():super(Uri.parse('https://example.invalid'),AppRole.employer);
 @override bool get signedIn=>active;
 @override Stream<SessionChange> get sessionChanges=>changes.stream;
 void expire(){active=false;changes.add(SessionChange.signedOut);}
 @override Future<dynamic> call(String op,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 if(op=='ListEmployerOrganizations')return [{'id':'00000000-0000-4000-8000-000000000001','name':'Private fixture organization','status':'Verified'}];
 throw StateError('Unexpected operation');
 }
 @override void close(){unawaited(changes.close());super.close();}
}
void main(){
 test('origin rejects non-root path and fragments',(){
 expect(()=>MobileApi(Uri.parse('https://example.invalid/other'),AppRole.candidate),throwsArgumentError);
 expect(()=>MobileApi(Uri.parse('https://example.invalid/#x'),AppRole.candidate),throwsArgumentError);
 });
 test('closed API rejects further operations locally',()async{
 final api=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate);
 api.close();api.close();
 await expectLater(api.call('GetServiceInfo'),throwsA(isA<ApiFailure>()));
 });
 testWidgets('session loss discards private navigation and returns to guest root',(t)async{
 t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);
 final api=SessionFixture();addTearDown(api.close);
 await t.pumpWidget(LiveApp(role:AppRole.employer,title:'Test app',designs:const [],api:api));await t.pumpAndSettle();
 await t.tap(find.text('جهات العمل'));await t.pumpAndSettle();
 expect(find.text('Private fixture organization'),findsOneWidget);
 api.expire();await t.pumpAndSettle();
 expect(find.text('Private fixture organization'),findsNothing);
 expect(find.text('تسجيل الدخول'),findsOneWidget);
 expect(find.text('جهات العمل'),findsNothing);
 expect(t.takeException(),isNull);
 });
}
