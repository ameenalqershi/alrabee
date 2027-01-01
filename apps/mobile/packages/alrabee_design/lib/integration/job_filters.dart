import 'package:flutter/material.dart';
import 'display.dart';
import 'pickers.dart';

class JobFilters {
 final List<String> cities,categories,employment,modes;
 final int? experienceYears;
 final String? publishedSince;
 JobFilters({List<String> cities=const[],List<String> categories=const[],List<String> employment=const[],List<String> modes=const[],this.experienceYears,this.publishedSince}):
 cities=List.unmodifiable(cities),categories=List.unmodifiable(categories),employment=List.unmodifiable(employment),modes=List.unmodifiable(modes);
 int get count=>cities.length+categories.length+employment.length+modes.length+(experienceYears!=null?1:0)+(publishedSince!=null?1:0);
}
List<String> searchTags(String text){
 final values=text.split(RegExp(r'[,،\n]')).map((x)=>x.trim()).where((x)=>x.isNotEmpty).toSet().toList();
 if(values.length>10||values.any((v)=>v.length>120||v.runes.any((r)=>r<32||r>=127&&r<=159)))throw const FormatException('Filter');
 return values;
}
int? searchExperience(String text){
 if(text.trim().isEmpty)return null;
 final n=int.tryParse(text.trim());
 if(n==null||n<0||n>50)throw const FormatException('Experience');
 return n;
}
class JobFiltersDialog extends StatefulWidget{
 final JobFilters initial;
 const JobFiltersDialog({super.key,required this.initial});
 @override State<JobFiltersDialog> createState()=>_JobFiltersDialogState();
}
class _JobFiltersDialogState extends State<JobFiltersDialog>{
 final city=TextEditingController(),category=TextEditingController(),years=TextEditingController();
 late final Set<String> types,modes;
 DateTime? date;String? error;
 @override void initState(){super.initState();final f=widget.initial;city.text=f.cities.join('، ');category.text=f.categories.join('، ');years.text=f.experienceYears?.toString()??'';types=f.employment.toSet();modes=f.modes.toSet();date=DateTime.tryParse(f.publishedSince??'')?.toLocal();}
 @override void dispose(){city.dispose();category.dispose();years.dispose();super.dispose();}
 Future<void> pick()async{
 final now=DateTime.now();
 final picked=await showDatePicker(context:context,initialDate:date??now,firstDate:DateTime(2000),lastDate:now);
 if(picked!=null&&mounted)setState(()=>date=picked);
 }
 void submit(){
 try{Navigator.pop(context,JobFilters(cities:searchTags(city.text),categories:searchTags(category.text),employment:types.toList(),modes:modes.toList(),experienceYears:searchExperience(years.text),publishedSince:date?.toUtc().toIso8601String()));}
 catch(_){setState(()=>error='تحقق من المرشحات: 10 قيم لكل حقل، والخبرة من 0 إلى 50 سنة.');}
 }
 Widget chips(List<String> list,Set<String> chosen)=>Wrap(spacing:4,children:[for(final value in list)FilterChip(label:Text(label(value)),selected:chosen.contains(value),onSelected:(on)=>setState(()=>on?chosen.add(value):chosen.remove(value)))]);
 @override Widget build(BuildContext context)=>AlertDialog(title:const Text('تصفية الوظائف'),content:SingleChildScrollView(child:Column(mainAxisSize:MainAxisSize.min,crossAxisAlignment:CrossAxisAlignment.stretch,children:[
 TextField(controller:city,decoration:InputDecoration(labelText:'المدن (افصل بفاصلة)',suffixIcon:suggestionButton(city,knownCities,append:true))),
 TextField(controller:category,decoration:InputDecoration(labelText:'التصنيفات (افصل بفاصلة)',suffixIcon:suggestionButton(category,knownCategories,append:true))),
 const Text('نوع الدوام'),chips(['FullTime','PartTime','Contract','Internship','Temporary'],types),
 const Text('نمط العمل'),chips(['OnSite','Remote','Hybrid'],modes),
 const Text('الوظائف عن بعد دون مدينة تظهر عند عدم تحديد مدينة.'),
 TextField(controller:years,keyboardType:TextInputType.number,decoration:const InputDecoration(labelText:'سنوات خبرتك (اختياري)')),
 TextButton.icon(onPressed:pick,icon:const Icon(Icons.calendar_today),label:Text(date==null?'من تاريخ النشر':'من ${date!.toIso8601String().substring(0,10)}')),
 if(date!=null)TextButton(onPressed:()=>setState(()=>date=null),child:const Text('إزالة التاريخ')),
 if(error!=null)Text(error!),
 ])),actions:[TextButton(onPressed:()=>Navigator.pop(context,JobFilters()),child:const Text('مسح الكل')),TextButton(onPressed:()=>Navigator.pop(context),child:const Text('إلغاء')),FilledButton(onPressed:submit,child:const Text('تطبيق'))]);
}
