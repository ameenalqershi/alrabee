import 'catalog.dart';
import 'generated/admin_a01.dart';
import 'generated/admin_a02.dart';
import 'generated/admin_a03.dart';
import 'generated/admin_a04.dart';
import 'generated/admin_a05.dart';
import 'generated/admin_a06.dart';
import 'generated/admin_a07.dart';
import 'generated/admin_a08.dart';
import 'generated/admin_a09.dart';
import 'generated/admin_a10.dart';
import 'generated/admin_a11.dart';
import 'generated/admin_a12.dart';
import 'generated/admin_a13.dart';
import 'generated/admin_a14.dart';
import 'generated/admin_a15.dart';
import 'generated/admin_a16.dart';
import 'generated/admin_a17.dart';
import 'generated/admin_a18.dart';
import 'generated/admin_a19.dart';
import 'generated/admin_a20.dart';
import 'generated/admin_a21.dart';
import 'generated/admin_a22.dart';
import 'generated/admin_a23.dart';
import 'generated/admin_a24.dart';
import 'generated/admin_a25.dart';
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
import 'generated/admin_a26.dart';
import 'generated/admin_a27.dart';
import 'generated/admin_a28.dart';
import 'generated/admin_a29.dart';
import 'generated/admin_a30.dart';
import 'generated/admin_a31.dart';
import 'generated/admin_a32.dart';
import 'generated/admin_a33.dart';
import 'generated/admin_a34.dart';
import 'generated/admin_a35.dart';
import 'generated/admin_a36.dart';
import 'generated/admin_a37.dart';
import 'generated/admin_a38.dart';
import 'generated/admin_a39.dart';

final adminScreens = <DesignScreen>[
  DesignScreen("A01", "لوحة الإدارة الرئيسية", () => AlrabeeAdminScreenA01()),
  DesignScreen("A02", "إدارة المستخدمين", () => AlrabeeAdminScreenA02()),
  DesignScreen("A03", "تفاصيل المستخدم", () => AlrabeeAdminScreenA03()),
  DesignScreen("A04", "تعليق أو استعادة حساب", () => AlrabeeAdminScreenA04()),
  DesignScreen("A05", "إدارة الشركات", () => AlrabeeAdminScreenA05()),
  DesignScreen("A06", "تفاصيل الشركة", () => AlrabeeAdminScreenA06()),
  DesignScreen("A07", "طابور التحقق من الشركات", () => AlrabeeAdminScreenA07()),
  DesignScreen("A08", "قرار التحقق من شركة", () => AlrabeeAdminScreenA08()),
  DesignScreen("A09", "إدارة الوظائف", () => AlrabeeAdminScreenA09()),
  DesignScreen("A10", "مراجعة إعلان وظيفة", () => AlrabeeAdminScreenA10()),
  DesignScreen("A11", "قرار مراجعة إعلان", () => AlrabeeAdminScreenA11()),
  DesignScreen("A12", "البلاغات والمخالفات", () => AlrabeeAdminScreenA12()),
  DesignScreen("A13", "تفاصيل البلاغ", () => AlrabeeAdminScreenA13()),
  DesignScreen("A14", "معالجة البلاغ", () => AlrabeeAdminScreenA14()),
  DesignScreen("A15", "الأدوار والصلاحيات", () => AlrabeeAdminScreenA15()),
  DesignScreen("A16", "دعوة مشرف وتعديل صلاحياته", () => AlrabeeAdminScreenA16()),
  DesignScreen("A17", "سجل التدقيق", () => AlrabeeAdminScreenA17()),
  DesignScreen("A18", "تفاصيل حدث التدقيق", () => AlrabeeAdminScreenA18()),
  DesignScreen("A19", "إحصاءات المنصة", () => AlrabeeAdminScreenA19()),
  DesignScreen("A20", "إعدادات المنصة", () => AlrabeeAdminScreenA20()),
  DesignScreen("A21", "طلبات تصدير وحذف البيانات", () => AlrabeeAdminScreenA21()),
  DesignScreen("A22", "مراجعة طلب خصوصية", () => AlrabeeAdminScreenA22()),
  DesignScreen("A23", "صحة النظام", () => AlrabeeAdminScreenA23()),
  DesignScreen("A24", "تسجيل دخول الإدارة", () => AlrabeeAdminScreenA24()),
  DesignScreen("A25", "التحقق الثنائي للإدارة", () => AlrabeeAdminScreenA25()),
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
  DesignScreen("A26", "طلبات الاحتياج الوظيفي", () => AlrabeeAdminScreenA26()),
  DesignScreen("A27", "تفاصيل طلب الاحتياج", () => AlrabeeAdminScreenA27()),
  DesignScreen("A28", "قرار مراجعة الاحتياج", () => AlrabeeAdminScreenA28()),
  DesignScreen("A29", "إعداد إعلان وظيفة", () => AlrabeeAdminScreenA29()),
  DesignScreen("A30", "معاينة ونشر الإعلان", () => AlrabeeAdminScreenA30()),
  DesignScreen("A31", "تعديل إعلان منشور", () => AlrabeeAdminScreenA31()),
  DesignScreen("A32", "إغلاق إعلان منشور", () => AlrabeeAdminScreenA32()),
  DesignScreen("A33", "إدارة طلبات التوظيف", () => AlrabeeAdminScreenA33()),
  DesignScreen("A34", "تفاصيل المرشح والطلب", () => AlrabeeAdminScreenA34()),
  DesignScreen("A35", "فرز وتحديث حالة الطلب", () => AlrabeeAdminScreenA35()),
  DesignScreen("A36", "تنسيق مقابلة مع المرشح", () => AlrabeeAdminScreenA36()),
  DesignScreen("A37", "التواصل مع جهة العمل", () => AlrabeeAdminScreenA37()),
  DesignScreen("A38", "طلبات إلغاء الاحتياج", () => AlrabeeAdminScreenA38()),
  DesignScreen("A39", "قرار إلغاء الاحتياج", () => AlrabeeAdminScreenA39()),
];
