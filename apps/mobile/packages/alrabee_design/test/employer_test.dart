import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/employer.dart';

Json org({String name='Example organization',String phone='+12345678901',String website='',int? version})=>organizationPayload(name:name,email:'example@example.invalid',phone:phone,city:'Example city',website:website,version:version);

void main(){
 test('organization create and update fields match contract',(){
  expect(org(),{'name':'Example organization','contactEmail':'example@example.invalid','contactPhone':'+12345678901','city':'Example city','website':null,'sector':null,'summary':null,'publicListing':false});
  final full=organizationPayload(name:'N',email:'example@example.invalid',phone:'٧٧١ ٢٣٤ ٥٦٧',city:'C',website:'',sector:' Energy ',summary:'About',publicListing:true,version:2);
  expect(full['contactPhone'],'+967771234567');expect(full['sector'],'Energy');expect(full['summary'],'About');expect(full['publicListing'],true);
  expect(org(version:3,website:'https://example.invalid')['version'],3);
 });
 test('invalid organization fields are rejected',(){
  expect(()=>org(phone:'123'),throwsFormatException);
  expect(()=>org(website:'http://example.invalid'),throwsFormatException);
  expect(()=>org(name:' '),throwsFormatException);
  expect(()=>org(version:0),throwsFormatException);
 });
 test('message draft has stable UUID and normalized text',(){
  final d=MessageDraft('  Example message  ');
  expect(d.id,matches(RegExp(r'^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$')));
  expect(d.payload,{'id':d.id,'body':'Example message'});
  expect(d.payload,d.payload);
  expect(MessageDraft('Example message').id,isNot(d.id));
 });
 test('empty and oversized messages are rejected',(){
  expect(()=>MessageDraft(' '),throwsFormatException);
  expect(()=>MessageDraft(List.filled(2001,'x').join()),throwsFormatException);
 });
 test('messaging is scoped to employer and staff',(){
  expect(messageOperation(AppRole.employer,send:true),'SendEmployerMessage');
  expect(messageOperation(AppRole.admin,send:false),'ReadStaffMessages');
  expect(()=>messageOperation(AppRole.candidate,send:true),throwsA(isA<ApiFailure>()));
 });
}
