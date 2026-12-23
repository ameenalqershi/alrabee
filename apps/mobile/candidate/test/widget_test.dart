import 'dart:io';
import 'dart:ui' as ui;
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/candidate.dart';
import 'package:alrabee_design/catalog.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    final loader = FontLoader('packages/alrabee_design/Tajawal');
    loader.addFont(rootBundle.load('packages/alrabee_design/assets/fonts/Tajawal-Regular.ttf'));
    loader.addFont(rootBundle.load('packages/alrabee_design/assets/fonts/Tajawal-Bold.ttf'));
    await loader.load();
  });

  testWidgets('all candidate design frames render', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    expect(candidateScreens.length, 36);
    for (final screen in candidateScreens) {
      await tester.pumpWidget(DesignCatalogApp(title: 'Test', screens: [screen], preview: screen));
      await tester.pump();
      expect(tester.takeException(), isNull, reason: screen.id);
      if (const bool.fromEnvironment('EXPORT_DESIGN_EVIDENCE')) {
        final boundary = tester.renderObject<RenderRepaintBoundary>(
          find.byKey(const ValueKey('design-frame')),
        );
        await tester.runAsync(() async {
          final image = await boundary.toImage(pixelRatio: 1);
          try {
            final bytes = await image.toByteData(format: ui.ImageByteFormat.png);
            final file = File('build/design-evidence/${screen.id}.png');
            await file.parent.create(recursive: true);
            await file.writeAsBytes(bytes!.buffer.asUint8List());
          } finally {
            image.dispose();
          }
        });
      }
    }
  });
}
