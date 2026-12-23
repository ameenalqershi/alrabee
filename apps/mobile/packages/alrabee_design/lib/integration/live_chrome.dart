import 'package:flutter/widgets.dart';

/// Generated Figma mock status bars are preserved in the design catalog.
class FigmaLiveChrome extends InheritedWidget {
 const FigmaLiveChrome({super.key,required super.child});
 static String statusText(BuildContext context,String mockValue)=>
  context.dependOnInheritedWidgetOfExactType<FigmaLiveChrome>()==null?mockValue:'';
 @override bool updateShouldNotify(FigmaLiveChrome oldWidget)=>false;
}
