import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'pickers.dart';
import 'figma_bindings.dart';
import 'workflow.dart' show modePicker;

String? profileText(String value,int max,{bool required=false,bool multiline=false}){
 final t=value.trim();
 if((required&&t.isEmpty)||value.length>max||value.runes.any((c)=>(c<32||c>=127&&c<=159)&&!(multiline&&[9,10,13].contains(c))))throw const FormatException('Profile text');
 return t.isEmpty?null:t;
}
DateTime profileDate(String raw,DateTime today){
 if(!RegExp(r'^\d{4}-\d{2}-\d{2}$').hasMatch(raw))throw const FormatException('Date');
 final parsed=DateTime.tryParse(raw);
 if(parsed==null||parsed.toIso8601String().substring(0,10)!=raw||parsed.isBefore(DateTime(1900))||parsed.isAfter(DateTime(today.year,today.month,today.day)))throw const FormatException('Date');
 return parsed;
}
Json profileEntry(String kind,{required String organization,required String title,required String start,required String end,String description='',required DateTime today}){
 if(!const ['experience','education'].contains(kind))throw ArgumentError.value(kind);
 final from=profileDate(start,today),to=end.isEmpty?null:profileDate(end,today);
 if(to!=null&&to.isBefore(from))throw const FormatException('Date range');
 final a=profileText(organization,160,required:true),b=profileText(title,160,required:true);
 return {if(kind=='experience')...{'employer':a,'title':b,'description':profileText(description,2000,multiline:true)}else...{'institution':a,'qualification':b},'start':start,'end':end.isEmpty?null:end};
}
List<String> profileSkills(String input){
 final values=input.split(RegExp(r'[,،\n]')).map((s)=>s.trim()).where((s)=>s.isNotEmpty).toList();
 final seen=<String>{};
 if(values.length>50||values.any((s)=>profileText(s,80,required:true)==null||!seen.add(s.toLowerCase())))throw const FormatException('Skills');
 return values;
}
Json profilePreferences(Json old,{required String title,required String city,required String? employment,required String? mode,required bool changedMode}){
 if(employment!=null&&!const ['FullTime','PartTime','Contract','Internship','Temporary'].contains(employment)||mode!=null&&!const ['Remote','OnSite','Hybrid'].contains(mode))throw const FormatException('Preferences');
 return {'desiredTitle':profileText(title,160),'desiredCity':profileText(city,120),'employmentType':employment,'workMode':mode,'remote':mode!=null?mode=='Remote':changedMode?false:old['remote']==true};
}

class ProfileEntriesPage extends StatefulWidget{
 final String kind;final List<Json> entries;
 const ProfileEntriesPage({super.key,required this.kind,required this.entries});
 @override State<ProfileEntriesPage> createState()=>_ProfileEntriesPageState();
}
class _ProfileEntriesPageState extends State<ProfileEntriesPage>{
 late final List<Json> entries=widget.entries.map((x)=>Map<String,dynamic>.of(x)).toList();
 bool get work=>widget.kind=='experience';
 int get limit=>work?30:20;
 Future<void> edit([int? index])async{
 final entry=await Navigator.push<Json>(context,MaterialPageRoute(builder:(_)=>ProfileEntryEditor(kind:widget.kind,entry:index==null?null:entries[index])));
 if(entry!=null&&mounted)setState((){if(index==null){if(entries.length<limit)entries.add(entry);}else{entries[index]=entry;}});
 }
 Future<void> remove(int index)async{
 final yes=await showDialog<bool>(context:context,builder:(c)=>AlertDialog(title:const Text('حذف هذا البند من المسودة؟'),actions:[TextButton(onPressed:()=>Navigator.pop(c,false),child:const Text('إلغاء')),TextButton(onPressed:()=>Navigator.pop(c,true),child:const Text('حذف'))]));
 if(yes==true&&mounted)setState(()=>entries.removeAt(index));
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:profileSectionFrame(widget.kind,ListView(padding:EdgeInsets.zero,children:[
 const Text('تُحفظ هذه التعديلات في المسودة حتى تضغط حفظ التعديلات في الملف الشخصي.'),
 action(work?'إضافة خبرة':'إضافة مؤهل',entries.length>=limit?null:()=>edit()),
 Text('${entries.length} / $limit'),
 for(var i=0;i<entries.length;i++)Card(child:ListTile(title:Text(textValue(entries[i][work?'title':'qualification'])),subtitle:Text('${textValue(entries[i][work?'employer':'institution'])} · ${textValue(entries[i]['start'])}'),trailing:Wrap(children:[IconButton(tooltip:'تعديل',onPressed:()=>edit(i),icon:const Icon(Icons.edit)),IconButton(tooltip:'حذف',onPressed:()=>remove(i),icon:const Icon(Icons.delete_outline))]))),
 action('اعتماد المسودة',()=>Navigator.pop(context,entries)),
 ]),()=>Navigator.pop(context))));
}
class ProfileEntryEditor extends StatefulWidget{
 final String kind;final Json? entry;
 const ProfileEntryEditor({super.key,required this.kind,this.entry});
 @override State<ProfileEntryEditor> createState()=>_ProfileEntryEditorState();
}
class _ProfileEntryEditorState extends State<ProfileEntryEditor>{
 final organization=TextEditingController(),title=TextEditingController(),start=TextEditingController(),end=TextEditingController(),description=TextEditingController();
 String? error;bool get work=>widget.kind=='experience';
 @override void initState(){super.initState();final e=widget.entry;
 organization.text=e?[work?'employer':'institution']??'';title.text=e?[work?'title':'qualification']??'';start.text=e?['start']??'';end.text=e?['end']??'';description.text=e?['description']??'';
 }
 @override void dispose(){for(final c in [organization,title,start,end,description])c.dispose();super.dispose();}
 Future<void> pick(TextEditingController c)async{
 final now=DateTime.now(),date=DateTime.tryParse(c.text);
 final chosen=await showDatePicker(context:context,firstDate:DateTime(1900),lastDate:now,initialDate:date!=null&&!date.isAfter(now)&&!date.isBefore(DateTime(1900))?date:now);
 if(chosen!=null&&mounted)setState(()=>c.text=chosen.toIso8601String().substring(0,10));
 }
 void save(){
 try{Navigator.pop(context,profileEntry(widget.kind,organization:organization.text,title:title.text,start:start.text,end:end.text,description:description.text,today:DateTime.now()));}
 catch(_){setState(()=>error='تحقق من الحقول والتواريخ: البداية مطلوبة والنهاية اختيارية، ولا تتجاوز تاريخ اليوم.');}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:profileSectionFrame(widget.kind,ListView(padding:EdgeInsets.zero,children:[
 TextField(controller:title,maxLength:160,decoration:InputDecoration(labelText:work?'المسمى الوظيفي':'المؤهل أو الشهادة')),
 TextField(controller:organization,maxLength:160,decoration:InputDecoration(labelText:work?'جهة العمل السابقة':'المؤسسة التعليمية')),
 for(final f in [(start,'تاريخ البداية'),(end,'تاريخ النهاية (اختياري)')])TextField(controller:f.$1,readOnly:true,onTap:()=>pick(f.$1),decoration:InputDecoration(labelText:f.$2,suffixIcon:const Icon(Icons.calendar_today))),
 TextButton(onPressed:()=>setState(()=>end.clear()),child:const Text('بدون تاريخ نهاية')),
 if(work)TextField(controller:description,maxLength:2000,maxLines:3,decoration:const InputDecoration(labelText:'وصف المسؤوليات')),
 if(error!=null)Text(error!),action(work?'حفظ الخبرة':'حفظ المؤهل',save),
 ]),()=>Navigator.pop(context))));
}
class ProfileSkillsPage extends StatefulWidget{
 final List<String> skills;final Json preferences;
 const ProfileSkillsPage({super.key,required this.skills,required this.preferences});
 @override State<ProfileSkillsPage> createState()=>_ProfileSkillsPageState();
}
class _ProfileSkillsPageState extends State<ProfileSkillsPage>{
 final skills=TextEditingController(),title=TextEditingController(),city=TextEditingController();
 String? employment,mode,error;bool changedMode=false;
 @override void initState(){super.initState();final p=widget.preferences;
 skills.text=widget.skills.join('، ');title.text=p['desiredTitle']??'';city.text=p['desiredCity']??'';employment=p['employmentType'];mode=p['workMode'];
 }
 @override void dispose(){for(final c in [skills,title,city])c.dispose();super.dispose();}
 void save(){
 try{Navigator.pop(context,{'skills':skills.text==widget.skills.join('، ')?List<String>.of(widget.skills):profileSkills(skills.text),'preferences':profilePreferences(widget.preferences,title:title.text,city:city.text,employment:employment,mode:mode,changedMode:changedMode)});}
 catch(_){setState(()=>error='تحقق من المهارات (حتى 50 مهارة مختلفة، 80 حرفًا لكل منها) والتفضيلات.');}
 }
 @override Widget build(BuildContext context)=>Scaffold(body:FigmaViewport(child:profileSectionFrame('skills',ListView(padding:EdgeInsets.zero,children:[
 TextField(controller:skills,maxLines:4,decoration:const InputDecoration(labelText:'المهارات، افصل بينها بفاصلة')),
 TextField(controller:title,maxLength:160,decoration:const InputDecoration(labelText:'المسمى المطلوب')),
 TextField(controller:city,maxLength:120,decoration:InputDecoration(labelText:'المدينة المفضلة',suffixIcon:suggestionButton(city,knownCities))),
 DropdownButtonFormField<String>(initialValue:employment??'',decoration:const InputDecoration(labelText:'نوع الدوام'),items:[const DropdownMenuItem(value:'',child:Text('غير محدد')),for(final x in ['FullTime','PartTime','Contract','Internship','Temporary'])DropdownMenuItem(value:x,child:Text(label(x)))],onChanged:(v)=>setState(()=>employment=v==''?null:v)),
 modePicker(mode,(v)=>setState((){mode=v;changedMode=true;})),
 if(error!=null)Text(error!),action('اعتماد المسودة',save),
 ]),()=>Navigator.pop(context))));
}
