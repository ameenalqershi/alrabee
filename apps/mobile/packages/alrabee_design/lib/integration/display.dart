import 'api.dart';
String msg(Object e)=>e is ApiFailure?e.message:'تعذر قراءة استجابة الخادم';
String textValue(dynamic v)=>v?.toString()??'—';
String label(dynamic v)=>const {'FullTime':'دوام كامل','PartTime':'دوام جزئي','Contract':'عقد','Internship':'تدريب','Temporary':'مؤقت','Remote':'عن بعد','OnSite':'حضوري','Hybrid':'هجين','Submitted':'مقدم','Review':'قيد المراجعة','UnderReview':'قيد المراجعة','NeedsInformation':'يحتاج معلومات','Approved':'معتمد','Rejected':'مرفوض','Accepted':'مقبول','Interview':'مقابلة','Withdrawn':'مسحوب','CancellationRequested':'طلب إلغاء','Cancelled':'ملغى','Draft':'مسودة','Pending':'قيد الانتظار','Published':'منشور','Closed':'مغلق','Available':'متاح','Unavailable':'غير متاح'}[v]??textValue(v);
List<Json> records(dynamic data)=>((data is List?data:(data as Json)['items']) as List).cast<Json>();
const _months=['يناير','فبراير','مارس','أبريل','مايو','يونيو','يوليو','أغسطس','سبتمبر','أكتوبر','نوفمبر','ديسمبر'];
/// Formats an ISO-8601 timestamp for people, in the device's local time. Anything that
/// is not a timestamp is returned unchanged. Appointments use `appointmentText`.
String dateText(dynamic v,{bool time=true}){
 if(v is! String)return textValue(v);
 final parsed=DateTime.tryParse(v);
 if(parsed==null||!RegExp(r'^\d{4}-\d{2}-\d{2}').hasMatch(v))return v;
 final d=parsed.isUtc?parsed.toLocal():parsed;
 final day='${d.day} ${_months[d.month-1]} ${d.year}';
 if(!time||!v.contains('T'))return day;
 return '$day، ${d.hour.toString().padLeft(2,'0')}:${d.minute.toString().padLeft(2,'0')}';
}
/// Normalises a contact number to +E.164: Arabic digits, spaces and a leading 00 are
/// accepted, and a nine-digit Yemeni mobile number gets its country code. Anything else
/// is returned for the validator to refuse; a country code is never guessed.
String normalizePhone(String value){
 const arabic='٠١٢٣٤٥٦٧٨٩',persian='۰۱۲۳۴۵۶۷۸۹';
 var v=value.split('').map((c)=>arabic.contains(c)?'${arabic.indexOf(c)}':persian.contains(c)?'${persian.indexOf(c)}':c).join().replaceAll(RegExp(r'[\s\-()]'),'');
 if(v.startsWith('00'))v='+${v.substring(2)}';
 if(RegExp(r'^0?7[0-9]{8}$').hasMatch(v))v='+967${v.substring(v.length-9)}';
 return v;
}
/// Arabic names for the audited actions; an action added later stays readable.
String actionText(dynamic v)=>const {
 'Create':'إنشاء','Edit':'تعديل','SubmitForPublication':'إرسال للنشر','Publish':'نشر','Reject':'رفض','Close':'إغلاق','Expire':'انتهاء المدة',
 'BeginReview':'بدء المراجعة','Resolve':'معالجة البلاغ','Dismiss':'رفض البلاغ','Suspend':'إيقاف الحساب','Reinstate':'إعادة تفعيل الحساب',
 'Application.Submitted':'تقديم طلب توظيف','Application.BeginReview':'بدء مراجعة طلب توظيف','Application.MarkInterview':'نقل طلب إلى المقابلة','Application.Accept':'قبول مرشح','Application.Reject':'رفض مرشح','Application.Withdraw':'سحب طلب توظيف','Application.Evaluated':'إضافة تقييم داخلي','Application.CandidateRead':'الاطلاع على ملف مرشح','Application.CvDownloaded':'الاطلاع على سيرة مرشح',
 'Staff.CvDownloaded':'الاطلاع على سيرة مرشح','Staff.LoginMfa':'دخول موظف','Staff.Logout':'خروج موظف','Staff.Disabled':'تعطيل موظف','Staff.PermissionsReplaced':'تغيير صلاحيات موظف','Staff.ProvisionedByOperator':'إنشاء حساب موظف',
 'Organization.Created':'تسجيل جهة عمل','Organization.Updated':'تعديل جهة عمل','Organization.Reviewed':'مراجعة جهة عمل',
 'Privacy.Exported':'تصدير بيانات شخصية','Privacy.ErasureRequested':'طلب حذف حساب','Privacy.ErasureRejected':'رفض حذف حساب','Privacy.RestrictedErasure':'تنفيذ حذف حساب',
 'Job.Create':'إنشاء إعلان','Job.Edit':'تعديل إعلان','Job.SubmitForPublication':'إرسال إعلان للنشر','Job.Publish':'نشر إعلان','Job.Reject':'رفض إعلان','Job.Close':'إغلاق إعلان','Job.Expire':'انتهاء مدة إعلان',
 'Interview.Invited':'دعوة إلى مقابلة','Interview.Confirmed':'تأكيد حضور مقابلة','Interview.Declined':'اعتذار عن مقابلة','Interview.Cancelled':'إلغاء مقابلة','Interview.Completed':'إكمال مقابلة','Interview.ApplicationTerminal':'إلغاء مقابلة لانتهاء الطلب',
 'Staffing.Submitted':'إرسال طلب احتياج','Staffing.BeginReview':'بدء مراجعة طلب احتياج','Staffing.RequestInformation':'طلب استكمال احتياج','Staffing.Clarify':'توضيح من جهة العمل','Staffing.Approve':'اعتماد طلب احتياج','Staffing.Reject':'رفض طلب احتياج','Staffing.RequestCancellation':'طلب إلغاء احتياج','Staffing.Cancel':'إلغاء طلب احتياج','Staffing.MessageSent':'رسالة على طلب احتياج',
 'Account.Suspend':'إيقاف حساب','Account.Reinstate':'إعادة تفعيل حساب','Report.Submitted':'بلاغ على إعلان','Report.BeginReview':'بدء مراجعة بلاغ','Report.Resolve':'معالجة بلاغ','Report.Dismiss':'رفض بلاغ',
 'Audit.Read':'قراءة سجل التدقيق','Audit.AccountHistoryRead':'قراءة سجل حساب',
}[v]??textValue(v);
/// Isolates left-to-right values (phone numbers, e-mail, links) inside Arabic text,
/// so that a leading "+" or trailing punctuation stays where it belongs.
String ltr(dynamic v)=>'\u2066${textValue(v)}\u2069';
