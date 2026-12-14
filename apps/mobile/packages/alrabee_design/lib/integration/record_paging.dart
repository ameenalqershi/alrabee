import 'api.dart';
import 'display.dart';

const candidateApplicationStatuses=['Submitted','Review','Interview','Accepted','Rejected','Withdrawn'];
Map<String,dynamic> recordQuery(String kind,String? status,Map<String,dynamic>? cursor){
 if(status!=null&&(kind!='applications'||!candidateApplicationStatuses.contains(status)))throw const FormatException('Application status');
 return {if(kind=='applications'||kind=='saved')'limit':'20',if(status!=null)'status':status,if(cursor!=null)...cursor};
}
Map<String,dynamic>? recordNext(String kind,dynamic response){
 if(kind=='applications'||kind=='saved'){
 if(response is! Json||response['items'] is! List)throw const FormatException('Page');
 final c=response['next'];
 if(c==null)return null;
 if(c is! Json)throw const FormatException('Cursor');
 final time=c[kind=='saved'?'savedAt':'createdAt'],id=c[kind=='saved'?'jobId':'id'];
 if(time is! String||DateTime.tryParse(time)==null||id is! String||id.isEmpty)throw const FormatException('Cursor');
 return kind=='saved'?{'beforeSavedAt':time,'beforeJobId':id}:{'beforeCreatedAt':time,'beforeId':id};
 }
 if(kind=='staffing'||kind=='staffjobs'){
 if(response is! List||response.length>50)throw const FormatException('Page');
 if(response.length==50){
 final id=records(response).last['id'];
 if(id is! String||id.isEmpty)throw const FormatException('Cursor');
 return {'after':id};
 }
 }
 return null;
}
String recordIdentity(String kind,Json row){
 final value=row[kind=='saved'?'jobId':'id'];
 if(value is! String||value.isEmpty)throw const FormatException('Record identity');
 return value;
}
List<Json> mergeRecordPages(String kind,List<Json> old,List<Json> incoming){
 final seen=old.map((r)=>recordIdentity(kind,r)).toSet();
 return [...old,...incoming.where((r)=>seen.add(recordIdentity(kind,r)))];
}
