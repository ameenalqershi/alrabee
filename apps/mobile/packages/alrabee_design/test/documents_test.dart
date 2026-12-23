import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/documents.dart';

const own='00000000-0000-4000-8000-000000000001';
const job='00000000-0000-4000-8000-000000000002';
final pdf=Uint8List.fromList('%PDF-1.7\nsynthetic'.codeUnits);
class Fixture extends MobileApi {
 final bool active;final Set<String> grants;final List<(String,Map<String,String>)> calls=[];
 Fixture(AppRole role,{this.active=true,this.grants=const {}}):super(Uri.parse('https://example.invalid'),role);
 @override bool get signedIn=>active;
 @override bool hasPermission(String permission)=>role==AppRole.admin&&active&&grants.contains(permission);
 @override Future<dynamic> call(String op,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 calls.add((op,path));return Uint8List.fromList('%PDF-1.7\nsynthetic'.codeUnits);
 }
}
void main(){
 TestWidgetsFlutterBinding.ensureInitialized();
 test('PDF response requires bounded size and signature',(){
 expect(checkedPdf(pdf),pdf);
 expect(()=>checkedPdf(Uint8List(5)),throwsFormatException);
 expect(()=>checkedPdf(Uint8List(documentLimit+1)),throwsFormatException);
 expect(()=>checkedPdf({'body':'PDF'}),throwsFormatException);
 });
 test('candidate reads own document route',()async{
 final api=Fixture(AppRole.candidate);addTearDown(api.close);
 expect(await readCv(api,ownId:own),pdf);
 expect(api.calls.single.$1,'DownloadCandidateCv');expect(api.calls.single.$2,{'id':own});
 });
 test('staff document route requires consent and both grants',()async{
 final api=Fixture(AppRole.admin,grants:{'ManageApplications','ReadCandidateDocuments'});addTearDown(api.close);
 await expectLater(readCv(api,jobId:job,applicationId:own),throwsA(isA<ApiFailure>()));
 expect(api.calls,isEmpty);
 expect(await readCv(api,jobId:job,applicationId:own,consent:true),pdf);
 expect(api.calls.single.$1,'DownloadApplicationCv');
 expect(api.calls.single.$2,{'job':job,'application':own});
 });
 test('employer, anonymous and staff missing grants are denied before network',()async{
 for(final api in [Fixture(AppRole.employer),Fixture(AppRole.candidate,active:false),Fixture(AppRole.admin,grants:{'ReadCandidateDocuments'})]){
 addTearDown(api.close);
 await expectLater(readCv(api,ownId:api.role==AppRole.candidate?own:null,jobId:job,applicationId:own,consent:true),throwsA(isA<ApiFailure>()));
 expect(api.calls,isEmpty);
 }
 });
 test('native save respects role and picker cancellation',()async{
 debugDefaultTargetPlatformOverride=TargetPlatform.android;
 addTearDown(()=>debugDefaultTargetPlatformOverride=null);
 final api=Fixture(AppRole.candidate),admin=Fixture(AppRole.admin);
 addTearDown(api.close);addTearDown(admin.close);
 int calls=0;
 final messenger=TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
 messenger.setMockMethodCallHandler(documentChannel,(call)async{calls++;expect(call.method,'save');expect(call.arguments['kind'],'pdf');return false;});
 addTearDown(()=>messenger.setMockMethodCallHandler(documentChannel,null));
 await expectLater(savePersonalFile(admin,pdf,pdf:true),throwsA(isA<ApiFailure>()));
 expect(calls,0);
 expect(await savePersonalFile(api,pdf,pdf:true),false);
 expect(calls,1);
 });
}
