// Shared live UI tour for the three mobile apps. It signs in with synthetic
// development credentials, opens every navigation entry that the signed-in role
// can see, waits for live data, fails on any uncaught exception or generic error
// banner, and (optionally) saves a screenshot of each screen.
//
// Run from an app directory against a development backend only, for example:
//   flutter test integration_test -d linux \
//     --dart-define=ALRABEE_API_ORIGIN=https://127.0.0.1:8443 \
//     --dart-define=TOUR_EMAIL=... --dart-define=TOUR_PASSWORD=... \
//     [--dart-define=TOUR_TOTP_SEED=<hex, staff only>] [--dart-define=TOUR_SHOTS=/tmp/shots]
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

const tourEmail = String.fromEnvironment('TOUR_EMAIL');
const tourPassword = String.fromEnvironment('TOUR_PASSWORD');
const tourSeed = String.fromEnvironment('TOUR_TOTP_SEED');
const tourShots = String.fromEnvironment('TOUR_SHOTS');

/// Messages that mean a screen failed to load rather than showing an empty state.
const failureTexts = ['تعذر إتمام العملية', 'تعذر الاتصال بالخادم', 'لا تملك صلاحية الوصول', 'يرجى تسجيل الدخول مجدداً', 'الخدمة غير متاحة مؤقتاً'];

/// Entries that are actions rather than screens, or that need a prior selection.
const skipped = {'تسجيل الخروج'};

/// Screens whose rows are toggles or actions rather than links to a detail screen.
const detailless = {'مركز المساعدة', 'معلومات الخصوصية', 'الأمان والجلسات', 'الإشعارات', 'تفضيلات الإشعارات', 'صلاحيات جلستي', 'معلومات الخدمة'};

Future<void> settle(WidgetTester tester, {int maxTicks = 100}) async {
  for (var i = 0; i < maxTicks; i++) {
    await tester.pump(const Duration(milliseconds: 100));
    if (find.byType(CircularProgressIndicator).evaluate().isEmpty && find.byType(LinearProgressIndicator).evaluate().isEmpty && i > 3) return;
  }
}

int _shot = 0;
Future<void> shot(String prefix, String name) async {
  if (tourShots.isEmpty) return;
  await Directory(tourShots).create(recursive: true);
  final file = '$tourShots/$prefix-${(++_shot).toString().padLeft(2, '0')}-${name.replaceAll(RegExp(r'\s+'), '_')}.png';
  await Process.run('import', ['-window', 'root', '-crop', '412x880+0+0', file]);
}

void expectHealthy(WidgetTester tester, String where) {
  final error = tester.takeException();
  expect(error, isNull, reason: 'uncaught exception on $where');
  for (final t in failureTexts) {
    expect(find.textContaining(t).evaluate(), isEmpty, reason: '"$t" shown on $where');
  }
}

List<String> visibleTitles() => [
      for (final e in find.descendant(of: find.byType(ListTile), matching: find.byType(Text)).evaluate())
        if ((e.widget as Text).data case final s? when s.isNotEmpty && !skipped.contains(s)) s,
    ];

/// Collects every entry of the home list, scrolling through lazily built items.
Future<List<String>> navTitles(WidgetTester tester) async {
  final seen = <String>[];
  final list = find.byType(Scrollable).first;
  for (var i = 0; i < 30; i++) {
    final before = seen.length;
    for (final t in visibleTitles()) {
      if (!seen.contains(t)) seen.add(t);
    }
    if (i > 0 && seen.length == before) break;
    await tester.drag(list, const Offset(0, -300));
    await settle(tester);
  }
  await tester.drag(list, const Offset(0, 5000));
  await settle(tester);
  return seen;
}

Future<void> openEntry(WidgetTester tester, String title) async {
  final target = find.descendant(of: find.byType(ListTile), matching: find.text(title));
  await tester.scrollUntilVisible(target, 200, scrollable: find.byType(Scrollable).first);
  await tester.tap(target.first);
  await settle(tester);
}

Future<void> back(WidgetTester tester) async {
  final nav = tester.state<NavigatorState>(find.byType(Navigator).first);
  nav.popUntil((r) => r.isFirst);
  await settle(tester);
}

Future<void> openAccount(WidgetTester tester) async {
  final tab = find.widgetWithText(NavigationDestination, 'حسابي');
  if (tab.evaluate().isEmpty) return;
  await tester.tap(tab);
  await settle(tester);
}

Future<void> signIn(WidgetTester tester) async {
  await openAccount(tester);
  await tester.tap(find.widgetWithText(FilledButton, 'تسجيل الدخول'));
  await settle(tester);
  await tester.enterText(find.byKey(const Key('email')), tourEmail);
  await tester.enterText(find.byKey(const Key('password')), tourPassword);
  if (tourSeed.isNotEmpty) await tester.enterText(find.byKey(const Key('mfa')), totp(tourSeed));
  await shot('00', 'login');
  await tester.tap(find.text('تسجيل الدخول').last);
  await settle(tester);
  expectHealthy(tester, 'login');
  await openAccount(tester);
  expect(find.widgetWithText(OutlinedButton, 'تسجيل الخروج'), findsOneWidget, reason: 'login did not complete');
}

/// Opens every screen reachable from each bottom navigation section.
Future<int> tour(WidgetTester tester, Widget app, String prefix) async {
  await tester.pumpWidget(app);
  await settle(tester);
  expectHealthy(tester, 'start');
  await shot(prefix, 'start');
  await signIn(tester);
  var visited = 0;
  final sections = [for (final e in find.byType(NavigationDestination).evaluate()) (e.widget as NavigationDestination).label];
  for (final section in sections.isEmpty ? [''] : sections) {
    if (section.isNotEmpty) {
      await tester.tap(find.widgetWithText(NavigationDestination, section));
      await settle(tester);
    }
    for (final title in await navTitles(tester)) {
      await openEntry(tester, title);
      expectHealthy(tester, '$section › $title');
      await shot(prefix, title);
      visited++;
      // Open the first record of a list screen, if any, to check its detail screen.
      final tile = find.byWidgetPredicate((w) => w is ListTile && w.onTap != null && w.title is Text);
      final record = tile.evaluate().isNotEmpty ? tile : find.text('عرض التفاصيل');
      if (!detailless.contains(title) && record.evaluate().isNotEmpty) {
        final w = record.evaluate().first.widget;
        final name = w is ListTile ? (w.title as Text).data ?? 'record' : 'record';
        await tester.tap(record.first);
        await settle(tester);
        expectHealthy(tester, '$section › $title › $name');
        await shot(prefix, '$title-تفاصيل');
        visited++;
      }
      await back(tester);
    }
  }
  await openAccount(tester);
  await tester.tap(find.widgetWithText(OutlinedButton, 'تسجيل الخروج'));
  await settle(tester);
  await openAccount(tester);
  expect(find.widgetWithText(FilledButton, 'تسجيل الدخول'), findsOneWidget, reason: 'logout did not return to the signed-out home');
  expectHealthy(tester, 'logout');
  return visited;
}




/// RFC 6238 TOTP (SHA-1, 30 s, 6 digits), for the synthetic development admin only.
String totp(String seedHex) {
  final key = [for (var i = 0; i < seedHex.length; i += 2) int.parse(seedHex.substring(i, i + 2), radix: 16)];
  final counter = DateTime.now().millisecondsSinceEpoch ~/ 30000;
  final msg = [for (var i = 7; i >= 0; i--) (counter >> (i * 8)) & 0xff];
  var k = key.length > 64 ? _sha1(key) : key;
  k = [...k, ...List.filled(64 - k.length, 0)];
  final h = _sha1([...k.map((b) => b ^ 0x5c), ..._sha1([...k.map((b) => b ^ 0x36), ...msg])]);
  final o = h[19] & 15;
  final v = ((h[o] & 0x7f) << 24) | (h[o + 1] << 16) | (h[o + 2] << 8) | h[o + 3];
  return (v % 1000000).toString().padLeft(6, '0');
}

List<int> _sha1(List<int> data) {
  int rotl(int x, int n) => ((x << n) | (x >> (32 - n))) & 0xffffffff;
  var h0 = 0x67452301, h1 = 0xEFCDAB89, h2 = 0x98BADCFE, h3 = 0x10325476, h4 = 0xC3D2E1F0;
  final bits = data.length * 8;
  final m = [...data, 0x80];
  while (m.length % 64 != 56) {
    m.add(0);
  }
  for (var i = 7; i >= 0; i--) {
    m.add((bits >> (i * 8)) & 0xff);
  }
  for (var c = 0; c < m.length; c += 64) {
    final w = List<int>.filled(80, 0);
    for (var i = 0; i < 16; i++) {
      w[i] = (m[c + 4 * i] << 24) | (m[c + 4 * i + 1] << 16) | (m[c + 4 * i + 2] << 8) | m[c + 4 * i + 3];
    }
    for (var i = 16; i < 80; i++) {
      w[i] = rotl(w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16], 1);
    }
    var a = h0, b = h1, cc = h2, d = h3, e = h4;
    for (var i = 0; i < 80; i++) {
      final (f, k) = i < 20 ? ((b & cc) | ((~b) & d), 0x5A827999) : i < 40 ? (b ^ cc ^ d, 0x6ED9EBA1) : i < 60 ? ((b & cc) | (b & d) | (cc & d), 0x8F1BBCDC) : (b ^ cc ^ d, 0xCA62C1D6);
      final t = (rotl(a, 5) + (f & 0xffffffff) + e + k + w[i]) & 0xffffffff;
      e = d;
      d = cc;
      cc = rotl(b, 30);
      b = a;
      a = t;
    }
    h0 = (h0 + a) & 0xffffffff;
    h1 = (h1 + b) & 0xffffffff;
    h2 = (h2 + cc) & 0xffffffff;
    h3 = (h3 + d) & 0xffffffff;
    h4 = (h4 + e) & 0xffffffff;
  }
  return [for (final h in [h0, h1, h2, h3, h4]) for (var i = 3; i >= 0; i--) (h >> (i * 8)) & 0xff];
}
