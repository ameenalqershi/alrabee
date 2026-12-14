import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/generated/candidate_09.dart';
import 'package:alrabee_design/integration/figma_bindings.dart';
void size(WidgetTester t){
 t.view.physicalSize=const Size(390,844);
 t.view.devicePixelRatio=1;
 addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);
}
Widget app(Widget child)=>MaterialApp(home:Scaffold(body:child),builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void main(){
 testWidgets('original catalog retains mock status text while live frame hides it',(t)async{
 size(t);
 await t.pumpWidget(app(const AlrabeeCandidateScreen09()));
 expect(find.text('9:41'),findsOneWidget);expect(find.text('100%'),findsOneWidget);
 await t.pumpWidget(app(const FigmaViewport(child:AlrabeeCandidateScreen09())));
 expect(find.text('9:41'),findsNothing);expect(find.text('100%'),findsNothing);
 expect(find.text('الربيع'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('candidate interview adapter does not disclose sample employer name',(t)async{
 size(t);
 await t.pumpWidget(app(FigmaViewport(child:recruitmentFrame('candidateInterview',const Text('Live appointment'),(){}))));
 expect(find.text('Live appointment'),findsOneWidget);
 expect(find.textContaining('شركة آفاق'),findsNothing);expect(find.textContaining('AR-1042'),findsNothing);
 expect(t.takeException(),isNull);
 });
 testWidgets('system error without retry callback offers a truthful back action',(t)async{
 size(t);
 await t.pumpWidget(app(FigmaViewport(child:systemFrame(SystemState.failed,(){}))));
 expect(find.widgetWithText(FilledButton,'عودة'),findsOneWidget);
 expect(find.text('إعادة المحاولة'),findsNothing);
 expect(t.takeException(),isNull);
 });
}
