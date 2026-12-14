import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/record_paging.dart';
void main(){
 const id='00000000-0000-4000-8000-000000000001';
 const time='2026-12-15T00:00:00Z';
 test('candidate status filter is retained with exact cursor',(){
 expect(recordQuery('applications','Review',{'beforeCreatedAt':time,'beforeId':id}),{'limit':'20','status':'Review','beforeCreatedAt':time,'beforeId':id});
 expect(()=>recordQuery('saved','Review',null),throwsFormatException);
 });
 test('saved and application cursors are distinct',(){
 expect(recordNext('saved',{'items':[],'next':{'savedAt':time,'jobId':id}}),{'beforeSavedAt':time,'beforeJobId':id});
 expect(recordNext('applications',{'items':[],'next':{'createdAt':time,'id':id}}),{'beforeCreatedAt':time,'beforeId':id});
 expect(()=>recordNext('applications',{'items':[],'next':{'id':id}}),throwsFormatException);
 });
 test('staffing uses raw 50-item page cursor',(){
 expect(recordNext('staffing',List.generate(50,(i)=>{'id':'row-$i'})),{'after':'row-49'});
 expect(recordNext('staffjobs',List.generate(49,(i)=>{'id':'row-$i'})),isNull);
 });
 test('page overlap is deduplicated by correct record identity',(){
 expect(mergeRecordPages('saved',[{'jobId':id}],[{'jobId':id},{'jobId':'other'}]).length,2);
 expect(mergeRecordPages('applications',[{'id':id}],[{'id':id}]).length,1);
 expect(()=>mergeRecordPages('saved',[],[{'id':id}]),throwsFormatException);
 });
}
