import 'package:flutter_test/flutter_test.dart';
import 'package:alrabee_design/integration/display.dart';
import 'package:alrabee_design/integration/pickers.dart';

void main() {
  test('appointments are shown in their own zone although the server answers in UTC', () {
    expect(appointmentText('2027-01-10T07:00:00+00:00', 'Asia/Aden'), '10 يناير 2027، 10:00 · توقيت اليمن (UTC+3)');
    expect(appointmentText('2027-01-10T22:30:00Z', 'Asia/Dubai'), '11 يناير 2027، 02:30 · توقيت الإمارات (UTC+4)');
    expect(appointmentText('2027-01-10T07:00:00Z', 'Africa/Cairo'), contains('بتوقيت جهازك (Africa/Cairo)'));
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
