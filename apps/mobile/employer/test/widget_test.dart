import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/employer.dart';
import 'package:alrabee_design/catalog.dart';

void main() {
  testWidgets('all employer design frames render', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    expect(employerScreens.length, 23);
    for (final screen in employerScreens) {
      await tester.pumpWidget(DesignCatalogApp(title: 'Test', screens: [screen], preview: screen));
      await tester.pump();
      expect(tester.takeException(), isNull, reason: screen.id);
    }
  });
}
