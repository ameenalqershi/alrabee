import 'dart:convert';
import 'dart:typed_data';
import 'package:file_selector/file_selector.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/cv.dart';

const id='00000000-0000-4000-8000-000000000001';
final sample=Uint8List.fromList(ascii.encode('%PDF-1.7\n synthetic fixture only'));
XFile file(String name,Uint8List bytes)=>XFile.fromData(bytes,path:name,name:name,mimeType:'application/pdf');
class TestApi extends MobileApi {
 final List<String> ops=[];
 Map<String,String>? sentHeaders;
 List<int>? sentBytes;
 Map<String,String>? sentPath;
 TestApi():super(Uri.parse('https://example.invalid'),AppRole.candidate);
 @override Future<dynamic> call(String operation,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true})async{
 ops.add(operation);sentHeaders=headers;sentBytes=pdf;sentPath=path;
 return {'id':id,'status':'Quarantined','name':'اختبار.pdf'};
 }
}
void main(){
 test('selecting no file sends no request',()async{
 final api=TestApi();addTearDown(api.close);
 expect(await uploadPickedCv(api,()async=>null),isNull);expect(api.ops,isEmpty);
 });
 test('PDF selection sends encoded filename and raw bytes and preserves scan status',()async{
 final api=TestApi();addTearDown(api.close);
 final r=await uploadPickedCv(api,()async=>file('اختبار.pdf',sample));
 expect(api.ops,['UploadCandidateCv']);
 expect(api.sentHeaders,{'X-File-Name':Uri.encodeComponent('اختبار.pdf')});
 expect(api.sentBytes,sample);
 expect(r?['status'],'Quarantined');
 expect(cvStatus(r?['status']),'بانتظار الفحص');
 });
 test('reject wrong extension, signature and oversized files before networking',()async{
 final api=TestApi();addTearDown(api.close);
 for(final f in [file('bad.txt',sample),file('bad.pdf',Uint8List.fromList([1,2,3,4,5])),file('large.pdf',Uint8List(maxPdfBytes+1))]){
 await expectLater(uploadPickedCv(api,()async=>f),throwsA(isA<CvFileFailure>()));
 }
 expect(api.ops,isEmpty);
 });
 test('replace uses existing document id instead of creating another record',()async{
 final api=TestApi();addTearDown(api.close);
 await uploadPickedCv(api,()async=>file('new.pdf',sample),replaceId:id);
 expect(api.ops,['ReplaceCandidateCv']);expect(api.sentPath,{'id':id});
 });
 test('real API adapter sends raw PDF content rather than JSON',()async{
 final requests=<http.Request>[];
 final api=MobileApi(Uri.parse('https://example.invalid'),AppRole.candidate,client:MockClient((r)async{
 requests.add(r);
 if(r.url.path.endsWith('/login'))return http.Response(jsonEncode({'accessToken':'synthetic','refreshToken':'synthetic-refresh','tokenType':'Bearer','session':{'accountKind':'Candidate','sessionId':'00000000-0000-4000-8000-000000000001','userId':'00000000-0000-4000-8000-000000000002','expiresAt':DateTime.now().toUtc().add(const Duration(days:1)).toIso8601String(),'accessExpiresAt':DateTime.now().toUtc().add(const Duration(minutes:10)).toIso8601String()}}),200);
 return http.Response(jsonEncode({'id':id,'status':'Clean'}),201);
 }));addTearDown(api.close);
 await api.login('test@example.invalid','synthetic-example');
 await uploadPickedCv(api,()async=>file('sample.pdf',sample));
 expect(requests.last.method,'POST');expect(requests.last.url.path,'/api/v1/candidate/cvs');
 expect(requests.last.headers['content-type'],'application/pdf');expect(requests.last.bodyBytes,sample);
 });
}
