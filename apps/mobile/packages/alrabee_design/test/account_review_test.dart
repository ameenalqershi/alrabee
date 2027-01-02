import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/account_review.dart';

const sample='00000000-0000-4000-8000-000000000001';
class Fixture extends MobileApi{
 final Set<String> grants;
 final Future<dynamic> Function(String,Map<String,String>,Json?) scenario;
 Fixture(this.grants,this.scenario):super(Uri.parse('https://example.invalid'),AppRole.admin);
 @override bool get signedIn=>true;
 @override bool hasPermission(String permission)=>grants.contains(permission);
 @override Future<dynamic> call(String op,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})=>scenario(op,path,body);
}
void size(WidgetTester t){t.view.physicalSize=const Size(390,844);t.view.devicePixelRatio=1;addTearDown(t.view.resetPhysicalSize);addTearDown(t.view.resetDevicePixelRatio);}
Widget app(Widget child)=>MaterialApp(home:child,builder:(context,c)=>Directionality(textDirection:TextDirection.rtl,child:c!));
void main(){
 test('decisions use exact revisions and supported fields',(){
 expect(accountLookupId(sample),true);expect(accountLookupId('00000000-0000-0000-0000-000000000000'),false);expect(accountLookupId('name'),false);
 expect(reviewPayload({'revision':3,'suspended':false},privacy:false,choice:true,reason:' Reason '),{'revision':3,'suspended':true,'reason':'Reason'});
 expect(reviewPayload({'revision':8,'status':'Pending'},privacy:true,choice:false,reason:'Reason'),{'revision':8,'approve':false,'reason':'Reason'});
 expect(()=>reviewPayload({'revision':3,'suspended':true},privacy:false,choice:true,reason:'Reason'),throwsFormatException);
 expect(()=>reviewPayload({'revision':8,'status':'Rejected'},privacy:true,choice:true,reason:'Reason'),throwsFormatException);
 });
 testWidgets('account without audit grant does not read history',(t)async{
 size(t);final ops=<String>[];
 final api=Fixture({'ManageUsers'},(op,path,body)async{ops.add(op);if(op=='ReadStaffDirectoryAccount')return {'account':{'userId':sample,'displayName':'Example person','email':'p@example.invalid','kind':'Candidate','emailConfirmed':true,'suspended':false,'erased':false,'createdAt':'2026-12-13T00:00:00Z'},'moderationRevision':4,'organizations':[],'applications':2,'staffingRequests':0};expect(op,'ReadAccountModeration');return {'userId':sample,'kind':'Candidate','suspended':false,'revision':4};});addTearDown(api.close);
 await t.pumpWidget(app(AccountDetailPage(api:api,userId:sample)));await t.pumpAndSettle();
 expect(ops,['ReadAccountModeration','ReadStaffDirectoryAccount']);expect(find.text('Example person'),findsOneWidget);expect(find.text('سجل القرارات'),findsNothing);expect(find.text('غير معلق'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('unauthorized account route does not load',(t)async{
 size(t);final api=Fixture({},(o,p,b)async=>fail('Unexpected read'));addTearDown(api.close);
 await t.pumpWidget(app(AccountDetailPage(api:api,userId:sample)));await t.pumpAndSettle();
 expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);expect(find.text('تعليق الحساب'),findsNothing);expect(t.takeException(),isNull);
 });
 testWidgets('decision requires explicit confirmation and does not replay stale revision',(t)async{
 size(t);final writes=<Json>[];
 final api=Fixture({'ManageUsers'},(op,path,body)async{expect(op,'ChangeAccountModeration');expect(path,{'id':sample});writes.add(body!);throw const ApiFailure(409);});addTearDown(api.close);
 await t.pumpWidget(app(ReviewDecisionPage(api:api,id:sample,snapshot:{'revision':4,'suspended':false},privacy:false,choice:true)));await t.pumpAndSettle();
 await t.enterText(find.byType(TextField),'Synthetic reason');await t.pump();
 await t.tap(find.widgetWithText(FilledButton,'مراجعة القرار'));await t.pumpAndSettle();
 expect(writes,isEmpty);await t.tap(find.widgetWithText(TextButton,'إلغاء'));await t.pumpAndSettle();expect(writes,isEmpty);
 await t.tap(find.widgetWithText(FilledButton,'مراجعة القرار'));await t.pumpAndSettle();
 await t.tap(find.widgetWithText(FilledButton,'تأكيد القرار'));await t.pumpAndSettle();
 expect(writes.single,{'revision':4,'suspended':true,'reason':'Synthetic reason'});
 expect(find.text('عودة لتحميل أحدث نسخة'),findsOneWidget);expect(t.takeException(),isNull);
 });
 testWidgets('privacy decision requires distinct permission',(t)async{
 size(t);final api=Fixture({'ManageUsers'},(o,p,b)async=>fail('Unexpected write'));addTearDown(api.close);
 await t.pumpWidget(app(ReviewDecisionPage(api:api,id:sample,snapshot:{'revision':4,'status':'Pending'},privacy:true,choice:true)));await t.pumpAndSettle();
 expect(find.text('لا تملك صلاحية الوصول'),findsOneWidget);expect(find.byType(TextField),findsNothing);expect(t.takeException(),isNull);
 });
}
