import 'package:flutter/material.dart';
import 'display.dart';

/// Suggested values shared with the web application so that searches match on both.
const knownCities=['صنعاء','عدن','تعز','الحديدة','إب','المكلا','ذمار','مأرب'];
const knownCategories=['تقنية','محاسبة','تسويق','تصميم','إدارة','مبيعات','هندسة','تعليم','صحة'];

/// A suggestion menu for a free-text field. `append` keeps earlier comma-separated values.
Widget suggestionButton(TextEditingController controller,List<String> values,{bool enabled=true,bool append=false,String tooltip='اختر من القائمة'})=>PopupMenuButton<String>(
 enabled:enabled,tooltip:tooltip,icon:const Icon(Icons.arrow_drop_down),
 itemBuilder:(_)=>[for(final v in values)PopupMenuItem(value:v,child:Text(v))],
 onSelected:(v){
  final current=controller.text.trim();
  controller.text=!append||current.isEmpty?v:current.split(RegExp(r'[,،]')).map((x)=>x.trim()).contains(v)?current:'$current، $v';
 },
);

/// Interview zones offered on mobile. All keep one offset throughout the year, so the
/// timestamp can be written without a time-zone database; the server still verifies it.
const interviewZones={'Asia/Aden':3,'Asia/Riyadh':3,'Asia/Baghdad':3,'Asia/Kuwait':3,'Asia/Qatar':3,'Europe/Istanbul':3,'Asia/Dubai':4,'Asia/Muscat':4};
/// Arabic name of an interview zone with its offset; other zones keep their own name.
String zoneText(dynamic zone){
 final name=const {'Asia/Aden':'توقيت اليمن','Asia/Riyadh':'توقيت السعودية','Asia/Baghdad':'توقيت العراق','Asia/Kuwait':'توقيت الكويت','Asia/Qatar':'توقيت قطر','Europe/Istanbul':'توقيت تركيا','Asia/Dubai':'توقيت الإمارات','Asia/Muscat':'توقيت عُمان'}[zone];
 return name==null?textValue(zone):'$name (UTC+${interviewZones[zone]})';
}
/// An appointment in its own time zone. The server answers in UTC whatever offset was
/// sent, so the wall-clock time is computed here; a zone this app does not know is shown
/// in the device's time and says so, rather than next to a zone it does not belong to.
String appointmentText(dynamic startsAt,dynamic zone){
 final at=DateTime.tryParse(textValue(startsAt))?.toUtc(),offset=interviewZones[zone];
 if(at==null)return textValue(startsAt);
 if(offset==null)return '${dateText(at.toIso8601String())} بتوقيت جهازك (${textValue(zone)})';
 final d=at.add(Duration(hours:offset));
 return '${dayText(d)}، ${_two(d.hour)}:${_two(d.minute)} · ${zoneText(zone)}';
}
String _two(int n)=>n.toString().padLeft(2,'0');
/// ISO-8601 wall-clock timestamp in `zone` with that zone's own offset.
String zonedTimestamp(DateTime day,TimeOfDay time,String zone){
 final offset=interviewZones[zone];
 if(offset==null)throw const FormatException('Zone');
 return '${day.year.toString().padLeft(4,'0')}-${_two(day.month)}-${_two(day.day)}T${_two(time.hour)}:${_two(time.minute)}:00+${_two(offset)}:00';
}
String timeText(TimeOfDay t)=>'${_two(t.hour)}:${_two(t.minute)}';
/// Read-only field that opens a picker; `value` is the text already chosen, or null.
Widget pickerField({required String title,required String? value,required VoidCallback? onTap,VoidCallback? onClear,IconData icon=Icons.calendar_today})=>InkWell(
 onTap:onTap,
 child:InputDecorator(
  isEmpty:value==null,
  decoration:InputDecoration(labelText:title,enabled:onTap!=null,suffixIcon:value!=null&&onClear!=null?IconButton(tooltip:'مسح $title',icon:const Icon(Icons.clear),onPressed:onClear):Icon(icon)),
  child:value==null?null:Text(value),
 ),
);
String dayText(DateTime d)=>dateText('${d.year.toString().padLeft(4,'0')}-${_two(d.month)}-${_two(d.day)}');
