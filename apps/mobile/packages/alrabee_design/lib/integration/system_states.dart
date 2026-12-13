import 'package:flutter/material.dart';
import 'api.dart';
import 'display.dart';
import 'figma_bindings.dart';

SystemState errorState(Object error)=>error is ApiFailure?switch(error.status){
 0=>SystemState.offline,401=>SystemState.expired,403=>SystemState.forbidden,_=>SystemState.failed,
 }:SystemState.failed;
class SystemStatePage extends StatelessWidget{
 final SystemState state;final VoidCallback? retry,signIn;
 final String? detail;
 const SystemStatePage({super.key,required this.state,this.retry,this.signIn,this.detail});
 @override Widget build(BuildContext context){
 void back()=>Navigator.maybePop(context);
 final proceed=switch(state){
 SystemState.empty||SystemState.offline||SystemState.failed=>retry,
 SystemState.expired=>signIn,
 _=>null,
 };
 return Scaffold(body:FigmaViewport(child:systemFrame(state,back,proceed:proceed,detail:detail)));
 }
}
/// Compact feedback for embedded lists, keeping search/filter controls visible.
class ListFeedback extends StatelessWidget{
 final bool busy,empty;final Object? error;final VoidCallback? retry,reset;
 const ListFeedback({super.key,required this.busy,required this.empty,this.error,this.retry,this.reset});
 @override Widget build(BuildContext context){
 if(busy)return const Center(child:CircularProgressIndicator());
 if(error!=null){
 final state=errorState(error!);
 return Column(children:[Text(msg(error!)),if(state!=SystemState.expired&&state!=SystemState.forbidden)TextButton(onPressed:retry,child:const Text('إعادة المحاولة'))]);
 }
 if(empty)return Column(children:[const Text('لا توجد نتائج'),if(reset!=null)TextButton(onPressed:reset,child:const Text('إعادة البحث'))]);
 return const SizedBox.shrink();
 }
}
