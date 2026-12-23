import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/figma_bindings.dart';
import 'package:alrabee_design/integration/system_states.dart';
import 'package:alrabee_design/integration/live_app.dart';

const id='00000000-0000-4000-8000-000000000001';
class Fixture extends MobileApi{
 int reads=0;
 Fixture():super(Uri.parse('https://example.invalid'),AppRole.candidate);
 @override Future<dynamic> call(String operation,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 expect(operation,'ReadPublicJob');expect(path,{'id':id});
 if(++reads==1)throw const ApiFailure(0);
 return {'id':id,'title':'Example job','description':'Example description','employmentType':'FullTime','city':'Example','workMode':'Remote'};
 }
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget c)=>MaterialApp(home:c,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void main(){
 test('error states distinguish offline, expired, forbidden and server failure',(){
 expect(errorState(const ApiFailure(0)),SystemState.offline);
 expect(errorState(const ApiFailure(401)),SystemState.expired);
 expect(errorState(const ApiFailure(403)),SystemState.forbidden);
 expect(errorState(const ApiFailure(503)),SystemState.failed);
 expect(errorState(const FormatException()),SystemState.failed);
 });
 testWidgets('generated offline frame retries actual job read',(t)async{
 size(t);final api=Fixture();addTearDown(api.close);
 await t.pumpWidget(app(JobPage(api:api,id:id)));await t.pumpAndSettle();
 expect(find.text('انقطاع الاتصال'),findsOneWidget);
 await t.tap(find.widgetWithText(FilledButton,'إعادة المحاولة'));await t.pumpAndSettle();
 expect(api.reads,2);expect(find.text('Example job'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('forbidden frame never invokes retry',(t)async{
 size(t);int retries=0;
 await t.pumpWidget(app(SystemStatePage(state:SystemState.forbidden,retry:()=>retries++)));await t.pumpAndSettle();
 expect(find.text('صلاحيات غير كافية'),findsOneWidget);
 expect(find.text('إعادة المحاولة'),findsNothing);
 expect(retries,0);expect(t.takeException(),isNull);
 });
 testWidgets('session state action invokes supplied sign-in callback',(t)async{
 size(t);int invoked=0;
 await t.pumpWidget(app(SystemStatePage(state:SystemState.expired,signIn:()=>invoked++)));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(FilledButton,'تسجيل الدخول'));await t.pumpAndSettle();
 expect(invoked,1);expect(t.takeException(),isNull);
 });
 testWidgets('job administration frames do not retain fictional employer names',(t)async{
 size(t);
 await t.pumpWidget(app(Scaffold(body:FigmaViewport(child:recordsFrame('staffjobs',const Text('Actual content'),(){})))));await t.pumpAndSettle();
 expect(find.text('Actual content'),findsOneWidget);expect(find.textContaining('شركة آفاق'),findsNothing);
 await t.pumpWidget(app(Scaffold(body:FigmaViewport(child:operationFrame('jobReview',const Text('Actual job'),(){})))));await t.pumpAndSettle();
 expect(find.text('Actual job'),findsOneWidget);expect(find.textContaining('مجموعة مدار'),findsNothing);
 expect(t.takeException(),isNull);
 });
}
