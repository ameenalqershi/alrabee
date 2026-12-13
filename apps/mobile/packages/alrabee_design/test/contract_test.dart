import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';

const id='00000000-0000-4000-8000-000000000001';
const stamp='2026-12-13T00:00:00Z';
const job={'id':id,'title':'مهندس برمجيات','city':'','employmentType':'FullTime','publishedAt':stamp,'expiresAt':null,'category':'تقنية','minimumExperienceYears':null,'workMode':'Remote'};
http.Response jsonResponse(Object data,[int status=200])=>http.Response.bytes(utf8.encode(jsonEncode(data)),status,headers:{'content-type':'application/json'});
MobileApi make(AppRole role,Future<http.Response> Function(http.Request) handler)=>MobileApi(Uri.parse('https://example.invalid'),role,client:MockClient(handler));
void main(){
 test('registry follows native OpenAPI operation ids',(){
  expect(operations.length,100);
  expect(operations['SearchPublicJobs']!.path,'/api/v1/jobs');
  expect(operations['SaveJob']!.method,'PUT');
  expect(operations['SubmitStaffing']!.requiredHeaders,['Idempotency-Key']);
  expect(operations.values.any((o)=>o.path.contains('/web/')),false);
 });
 test('search serializes Arabic, repeated filters and keyset cursor',() async{
  final calls=<http.Request>[];
  final api=make(AppRole.candidate,(r)async{
   calls.add(r);return jsonResponse({'items':[job],'next':calls.length==1?{'publishedAt':stamp,'id':id}:null});
  });addTearDown(api.close);
  final first=await api.jobs(term:'مهندس',modes:['Remote','Hybrid']);
  expect(first['items'][0]['title'],'مهندس برمجيات');
  expect(calls.first.url.queryParametersAll['workMode'],['Remote','Hybrid']);
  expect(calls.first.url.queryParameters['q'],'مهندس');
  final second=await api.jobs(term:'مهندس',modes:['Remote','Hybrid'],cursor:first['next']);
  expect(second['next'],isNull);expect(calls.last.url.queryParameters['beforeId'],id);
  expect(calls.last.url.queryParameters['beforePublishedAt'],stamp);
 });
 test('detail returns current canonical description without guessed company data',()async{
  final api=make(AppRole.candidate,(r)async{
   expect(r.method,'GET');expect(r.url.path,'/api/v1/jobs/$id');
   return jsonResponse({...job,'description':'وصف حقيقي للاختبار','canonicalPath':'/jobs/$id','structuredData':{'hiringOrganization':{'name':'Confidential'}}});
  });addTearDown(api.close);
  final result=await api.call('ReadPublicJob',path:{'id':id});
  expect(result['description'],'وصف حقيقي للاختبار');
  expect(result['structuredData']['hiringOrganization']['name'],'Confidential');
 });
 for(final status in [400,403,404,409,429,503]){
  test('non-success $status becomes application error',() async{
   final api=make(AppRole.candidate,(_)async=>jsonResponse({'status':status},status));addTearDown(api.close);
   await expectLater(api.jobs(),throwsA(isA<ApiFailure>().having((e)=>e.status,'status',status)));
  });
 }
}
