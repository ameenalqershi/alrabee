import 'package:flutter/material.dart';

class DesignScreen {
  final String id;
  final String title;
  final Widget Function() build;
  const DesignScreen(this.id, this.title, this.build);
}

/// A design-only catalog. Not a production role authorization boundary.
class DesignCatalogApp extends StatelessWidget {
  final String title;
  final List<DesignScreen> screens;
  final DesignScreen? preview;
  const DesignCatalogApp({super.key, required this.title, required this.screens, this.preview});

  @override
  Widget build(BuildContext context) => MaterialApp(
    debugShowCheckedModeBanner: false,
    theme: ThemeData(fontFamily: 'packages/alrabee_design/Tajawal', colorSchemeSeed: const Color(0xFFEA580C)),
    builder: (context, child) => Directionality(textDirection: TextDirection.rtl, child: child!),
    home: preview != null ? DesignPreview(screen: preview!) : Scaffold(
      appBar: AppBar(title: Text(title)),
      body: ListView(children: [
        const ListTile(title: Text('معاينة التصميم — بيانات تجريبية فقط')),
        for (final screen in screens) ListTile(
          title: Text(screen.title),
          subtitle: Text(screen.id),
          onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => DesignPreview(screen: screen))),
        ),
      ]),
    ),
  );
}

class DesignPreview extends StatelessWidget {
  final DesignScreen screen;
  const DesignPreview({super.key, required this.screen});
  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(child: Center(child: FittedBox(fit: BoxFit.contain, child: SizedBox(width: 390, height: 844, child: RepaintBoundary(key: const ValueKey('design-frame'), child: screen.build()))))),
  );
}
