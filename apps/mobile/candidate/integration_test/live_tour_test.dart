import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/candidate.dart';

import '../../integration_support/live_tour.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets('live tour: every screen of the signed-in role loads', (tester) async {
    final visited = await tour(tester, LiveApp(role: AppRole.candidate, title: "الربيع — الباحث عن عمل", designs: candidateScreens), 'candidate');
    expect(visited, greaterThan(3));
  }, skip: tourEmail.isEmpty, timeout: const Timeout(Duration(minutes: 10)));
}
