import 'api.dart';
String msg(Object e)=>e is ApiFailure?e.message:'تعذر قراءة استجابة الخادم';
String textValue(dynamic v)=>v?.toString()??'—';
String label(dynamic v)=>const {'FullTime':'دوام كامل','PartTime':'دوام جزئي','Contract':'عقد','Internship':'تدريب','Temporary':'مؤقت','Remote':'عن بعد','OnSite':'حضوري','Hybrid':'هجين','Submitted':'مقدم','Review':'قيد المراجعة','UnderReview':'قيد المراجعة','NeedsInformation':'يحتاج معلومات','Approved':'معتمد','Rejected':'مرفوض','Accepted':'مقبول','Interview':'مقابلة','Withdrawn':'مسحوب','CancellationRequested':'طلب إلغاء','Cancelled':'ملغى','Available':'متاح','Unavailable':'غير متاح'}[v]??textValue(v);
List<Json> records(dynamic data)=>((data is List?data:(data as Json)['items']) as List).cast<Json>();
