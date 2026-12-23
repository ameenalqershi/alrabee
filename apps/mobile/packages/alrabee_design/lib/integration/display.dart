import 'api.dart';
String msg(Object e)=>e is ApiFailure?e.message:'تعذر قراءة استجابة الخادم';
String textValue(dynamic v)=>v?.toString()??'—';
String label(dynamic v)=>const {'FullTime':'دوام كامل','PartTime':'دوام جزئي','Contract':'عقد','Internship':'تدريب','Temporary':'مؤقت','Remote':'عن بعد','OnSite':'حضوري','Hybrid':'هجين','Submitted':'مقدم','Review':'قيد المراجعة','UnderReview':'قيد المراجعة','NeedsInformation':'يحتاج معلومات','Approved':'معتمد','Rejected':'مرفوض','Accepted':'مقبول','Interview':'مقابلة','Withdrawn':'مسحوب','CancellationRequested':'طلب إلغاء','Cancelled':'ملغى','Draft':'مسودة','Pending':'قيد الانتظار','Published':'منشور','Closed':'مغلق','Available':'متاح','Unavailable':'غير متاح'}[v]??textValue(v);
List<Json> records(dynamic data)=>((data is List?data:(data as Json)['items']) as List).cast<Json>();
const _months=['يناير','فبراير','مارس','أبريل','مايو','يونيو','يوليو','أغسطس','سبتمبر','أكتوبر','نوفمبر','ديسمبر'];
/// Formats an ISO-8601 timestamp for people. Server times are shown in the device's
/// local time; an appointment keeps the wall-clock time written in its own offset
/// (`keepOffset`), because it is shown next to its time zone. Anything that is not
/// a timestamp is returned unchanged.
String dateText(dynamic v,{bool keepOffset=false,bool time=true}){
 if(v is! String)return textValue(v);
 final parsed=DateTime.tryParse(v);
 if(parsed==null||!RegExp(r'^\d{4}-\d{2}-\d{2}').hasMatch(v))return v;
 DateTime d=parsed.toLocal();
 if(keepOffset){final m=RegExp(r'^(\d{4})-(\d{2})-(\d{2})(?:[T ](\d{2}):(\d{2}))?').firstMatch(v)!;d=DateTime(int.parse(m[1]!),int.parse(m[2]!),int.parse(m[3]!),int.parse(m[4]??'0'),int.parse(m[5]??'0'));}
 final day='${d.day} ${_months[d.month-1]} ${d.year}';
 if(!time||!v.contains('T'))return day;
 return '$day، ${d.hour.toString().padLeft(2,'0')}:${d.minute.toString().padLeft(2,'0')}';
}
/// Isolates left-to-right values (phone numbers, e-mail, links) inside Arabic text,
/// so that a leading "+" or trailing punctuation stays where it belongs.
String ltr(dynamic v)=>'\u2066${textValue(v)}\u2069';
