import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/display.dart';

void main() {
  test('appointments keep the wall-clock time written in their own offset', () {
    expect(dateText('2026-12-24T07:00:00+03:00', keepOffset: true), '24 ديسمبر 2026، 07:00');
  });
  test('server timestamps are shown in local time without raw ISO text', () {
    final text = dateText('2026-12-23T02:04:00.717107+00:00');
    expect(text, contains('2026'));
    expect(text, isNot(contains('T')));
    expect(text, isNot(contains('+00:00')));
  });
  test('dates without time and non-timestamps', () {
    expect(dateText('2026-01-05'), '5 يناير 2026');
    expect(dateText('not a date'), 'not a date');
    expect(dateText(null), '—');
  });
  test('job statuses are translated', () {
    expect(label('Published'), 'منشور');
    expect(label('Draft'), 'مسودة');
  });
  test('left-to-right values are isolated', () {
    expect(ltr('+967771000000'), '\u2066+967771000000\u2069');
  });
}
