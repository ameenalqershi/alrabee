import 'dart:async';
import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';

const userId = '00000000-0000-4000-8000-000000000001';
const sessionId = '00000000-0000-4000-8000-000000000002';
Json tokens(DateTime now, {String user = userId, String access = 'synthetic-old'}) => {
  'accessToken': access, 'refreshToken': 'synthetic-refresh-$access', 'tokenType': 'Bearer',
  'session': {'sessionId': sessionId, 'userId': user, 'accountKind': 'Candidate',
    'permissions': ['ReadAudit'],
    'accessExpiresAt': now.add(const Duration(minutes:10)).toIso8601String(),
    'expiresAt': now.add(const Duration(hours:1)).toIso8601String()},
};
http.Response response(Json data) => http.Response(jsonEncode(data), 200,
  headers: {'content-type': 'application/json'});

void main() {
  for (final role in [AppRole.candidate, AppRole.admin]) {
    test('$role expires locally after resume without an HTTP request', () async {
      var now = DateTime.utc(2030);
      var calls = 0;
      final api = MobileApi(Uri.parse('https://example.invalid'), role, clock: () => now,
        client: MockClient((r) async { calls++; return response(tokens(now)); }));
      addTearDown(api.close);
      await api.login('fixture@example.invalid', 'synthetic', code: '000000');
      final lost = api.sessionChanges.firstWhere((e) => e == SessionChange.signedOut);
      now = now.add(const Duration(hours:2));
      api.checkSessionExpiry();
      await lost;
      expect(api.signedIn, isFalse);
      expect(api.hasPermission('ReadAudit'), isFalse);
      await expectLater(api.call(role == AppRole.admin ? 'GetCurrentStaffSession' : 'GetCurrentPublicSession'),
        throwsA(isA<ApiFailure>().having((e) => e.status, 'status', 401)));
      expect(calls, 1);
    });
  }

  for (final defect in ['expiry missing', 'expiry past', 'identity missing', 'access expiry missing']) {
    test('rejects $defect before granting local access', () async {
      final now = DateTime.utc(2030);
      final data = tokens(now);
      final s = data['session'] as Json;
      switch (defect) {
        case 'expiry missing': s.remove('expiresAt');
        case 'expiry past': s['expiresAt'] = now.subtract(const Duration(seconds:1)).toIso8601String();
        case 'identity missing': s.remove('userId');
        case 'access expiry missing': s.remove('accessExpiresAt');
      }
      final api = MobileApi(Uri.parse('https://example.invalid'), AppRole.candidate,
        clock: () => now, client: MockClient((r) async => response(data)));
      addTearDown(api.close);
      await expectLater(api.login('fixture@example.invalid', 'synthetic'), throwsFormatException);
      expect(api.signedIn, isFalse);
    });
  }

  test('concurrent unauthorized reads serialize rotating refresh', () async {
    final now = DateTime.utc(2030);
    final refreshed = Completer<http.Response>();
    final started = Completer<void>();
    var refreshes = 0;
    final api = MobileApi(Uri.parse('https://example.invalid'), AppRole.candidate,
      clock: () => now, client: MockClient((r) async {
        if (r.url.path.endsWith('/login')) return response(tokens(now));
        if (r.url.path.endsWith('/refresh')) { refreshes++; if (!started.isCompleted) started.complete(); return refreshed.future; }
        if (r.headers['Authorization'] == 'Bearer synthetic-old') return http.Response('', 401);
        expect(r.headers['Authorization'], 'Bearer synthetic-new');
        return response({'sessionId': sessionId});
      }));
    addTearDown(api.close);
    await api.login('fixture@example.invalid', 'synthetic');
    final a = api.call('GetCurrentPublicSession');
    final b = api.call('GetCurrentPublicSession');
    await started.future;
    refreshed.complete(response(tokens(now, access: 'synthetic-new')));
    await Future.wait([a, b]);
    expect(refreshes, 1);
    expect(api.signedIn, isTrue);
  });

  test('refresh response cannot switch the authenticated account', () async {
    final now = DateTime.utc(2030);
    final api = MobileApi(Uri.parse('https://example.invalid'), AppRole.candidate,
      clock: () => now, client: MockClient((r) async {
        if (r.url.path.endsWith('/login')) return response(tokens(now));
        if (r.url.path.endsWith('/refresh')) return response(tokens(now,
          user: '00000000-0000-4000-8000-000000000003', access: 'synthetic-new'));
        return http.Response('', 401);
      }));
    addTearDown(api.close);
    await api.login('fixture@example.invalid', 'synthetic');
    await expectLater(api.call('GetCurrentPublicSession'), throwsFormatException);
    expect(api.signedIn, isFalse);
  });
}
