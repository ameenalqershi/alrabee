import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/employer.dart';

const sampleId='00000000-0000-4000-8000-000000000001';
class FakeApi extends MobileApi {
 final Future<dynamic> Function(String, Map<String,String>, Json?) run;
 FakeApi(this.run,{AppRole role=AppRole.employer}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>true;
 @override Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>run(id,path,body);
}
Widget app(Widget body)=>MaterialApp(home:body,builder:(context,child)=>Directionality(textDirection:TextDirection.rtl,child:child!));
void size(WidgetTester t){
 t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);
}
void main(){
 testWidgets('retry retains exactly the previous message payload',(t)async{
 size(t);final writes=<Json>[];
 final api=FakeApi((op,path,body)async{
 expect(path,{'id':sampleId});
 if(op=='ReadEmployerMessages')return {'items':[],'next':null};
 expect(op,'SendEmployerMessage');
 writes.add(Map.of(body!));
 if(writes.length==1)throw const ApiFailure(0);
 return {...body,'requestId':sampleId,'senderRole':'Employer'};
 });
 addTearDown(api.close);
 await t.pumpWidget(app(StaffingMessagesPage(api:api,requestId:sampleId)));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Example message');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'إرسال رسالة'));await t.pumpAndSettle();
 expect(writes.length,1);
 expect(t.widget<TextField>(find.byType(TextField)).enabled,false);
 await t.tap(find.widgetWithText(FilledButton,'إعادة المحاولة'));await t.pumpAndSettle();
 expect(writes.length,2);expect(writes[0],writes[1]);
 expect(t.widget<TextField>(find.byType(TextField)).controller!.text,'');
 expect(t.takeException(),isNull);
 });
 testWidgets('read-only request has no composer',(t)async{
 size(t);
 final api=FakeApi((op,path,body)async{
 expect(op,'ReadEmployerMessages');return {'items':[],'next':null};
 });
 addTearDown(api.close);
 await t.pumpWidget(app(StaffingMessagesPage(api:api,requestId:sampleId,readOnly:true)));await t.pumpAndSettle();
 expect(find.byType(TextField),findsNothing);
 expect(find.text('هذا الطلب للقراءة فقط.'),findsOneWidget);
 expect(t.takeException(),isNull);
 });
 testWidgets('candidate never loads employer messages',(t)async{
 size(t);final api=FakeApi((op,path,body)async=>fail('Unexpected call'),role:AppRole.candidate);addTearDown(api.close);
 await t.pumpWidget(app(StaffingMessagesPage(api:api,requestId:sampleId)));await t.pumpAndSettle();
 expect(find.text('لا تملك صلاحية المراسلة'),findsOneWidget);
 expect(find.byType(TextField),findsNothing);expect(t.takeException(),isNull);
 });
}
