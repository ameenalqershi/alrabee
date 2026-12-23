import 'catalog.dart';
import 'generated/shared_s01.dart';
import 'generated/shared_s02.dart';
import 'generated/shared_s03.dart';
import 'generated/shared_s04.dart';
import 'generated/shared_s05.dart';
import 'generated/shared_s06.dart';
import 'generated/shared_s07.dart';
import 'generated/shared_s08.dart';
import 'generated/shared_s09.dart';
import 'generated/shared_s10.dart';
import 'generated/shared_s11.dart';
import 'generated/shared_s12.dart';
import 'generated/shared_s13.dart';
import 'generated/employer_r01.dart';
import 'generated/employer_r02.dart';
import 'generated/employer_r03.dart';
import 'generated/employer_r04.dart';
import 'generated/employer_r05.dart';
import 'generated/employer_r06.dart';
import 'generated/employer_r07.dart';
import 'generated/employer_r08.dart';
import 'generated/employer_r09.dart';
import 'generated/employer_r10.dart';

final employerScreens = <DesignScreen>[
  DesignScreen("S01", "تأكيد الحساب", () => AlrabeeSharedScreenS01()),
  DesignScreen("S02", "نسيت كلمة المرور", () => AlrabeeSharedScreenS02()),
  DesignScreen("S03", "إعادة تعيين كلمة المرور", () => AlrabeeSharedScreenS03()),
  DesignScreen("S04", "الأمان والجلسات", () => AlrabeeSharedScreenS04()),
  DesignScreen("S05", "الشروط وسياسة الخصوصية", () => AlrabeeSharedScreenS05()),
  DesignScreen("S06", "مركز المساعدة", () => AlrabeeSharedScreenS06()),
  DesignScreen("S07", "نتائج فارغة", () => AlrabeeSharedScreenS07()),
  DesignScreen("S08", "انقطاع الاتصال", () => AlrabeeSharedScreenS08()),
  DesignScreen("S09", "حدث خطأ غير متوقع", () => AlrabeeSharedScreenS09()),
  DesignScreen("S10", "لا تملك صلاحية الوصول", () => AlrabeeSharedScreenS10()),
  DesignScreen("S11", "حالة التحميل", () => AlrabeeSharedScreenS11()),
  DesignScreen("S12", "تأكيد الإجراء", () => AlrabeeSharedScreenS12()),
  DesignScreen("S13", "انتهت الجلسة", () => AlrabeeSharedScreenS13()),
  DesignScreen("R01", "طلباتي", () => AlrabeeEmployerScreenR01()),
  DesignScreen("R02", "طلب احتياج وظيفي جديد", () => AlrabeeEmployerScreenR02()),
  DesignScreen("R03", "تفاصيل الاحتياج", () => AlrabeeEmployerScreenR03()),
  DesignScreen("R04", "استكمال طلب الاحتياج", () => AlrabeeEmployerScreenR04()),
  DesignScreen("R05", "تم استلام طلب الاحتياج", () => AlrabeeEmployerScreenR05()),
  DesignScreen("R06", "طلب إلغاء الاحتياج", () => AlrabeeEmployerScreenR06()),
  DesignScreen("R07", "التواصل مع إدارة الربيع", () => AlrabeeEmployerScreenR07()),
  DesignScreen("R08", "بيانات جهة العمل", () => AlrabeeEmployerScreenR08()),
  DesignScreen("R09", "إشعارات طلباتي", () => AlrabeeEmployerScreenR09()),
  DesignScreen("R10", "تسجيل جهة عمل", () => AlrabeeEmployerScreenR10()),
];
