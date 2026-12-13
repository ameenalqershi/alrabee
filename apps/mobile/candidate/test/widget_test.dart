import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/candidate.dart';
import 'package:alrabee_design/catalog.dart';

void main() {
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
    }
  });
}
