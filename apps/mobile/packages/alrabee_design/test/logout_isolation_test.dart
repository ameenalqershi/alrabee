import 'dart:async';
import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:alrabee_design/integration/api.dart';

http.Response session(AppRole role, String token) => http.Response(
  jsonEncode({'accessToken': token, 'refreshToken': 'synthetic-refresh-$token', 'tokenType': 'Bearer',
    'session': {'sessionId': '00000000-0000-4000-8000-000000000001',
      'userId': '00000000-0000-4000-8000-000000000002',
      'expiresAt': DateTime.now().toUtc().add(const Duration(days:1)).toIso8601String(),
      'accessExpiresAt': DateTime.now().toUtc().add(const Duration(minutes:10)).toIso8601String(),
      'accountKind': role == AppRole.candidate ? 'Candidate' : 'Employer',
      'permissions': ['ReadAudit']}}), 200,
  headers: {'content-type': 'application/json'},
);

void main() {
  for (final role in AppRole.values) {
    test('$role logout immediately blocks private calls and uses captured token', () async {
      final reply = Completer<http.Response>();
      final sent = Completer<http.Request>();
      final api = MobileApi(Uri.parse('https://example.invalid'), role,
        client: MockClient((r) async {
          if (r.url.path.endsWith('/login')) return session(role, 'synthetic-old');
          sent.complete(r);
          return reply.future;
        }));
      addTearDown(api.close);
      await api.login('synthetic@example.invalid', 'fixture', code: '000000');
      final done = api.logout();
      expect(api.signedIn, isFalse);
      expect(api.hasPermission('ReadAudit'), isFalse);
      await expectLater(api.call(role == AppRole.admin ? 'GetCurrentStaffSession' : 'GetCurrentPublicSession'),
        throwsA(isA<ApiFailure>()));
      final request = await sent.future;
      expect(request.headers['Authorization'], 'Bearer synthetic-old');
      expect(request.followRedirects, isFalse);
      expect(request.url.path, role == AppRole.admin ? '/api/v1/staff/sessions/logout' : '/api/v1/sessions/logout');
      reply.complete(http.Response('', 204));
      await done;
      expect(api.signedIn, isFalse);
    });
  }

  for (final status in [204, 401, 503]) {
    test('late logout $status cannot clear or refresh a newer login', () async {
      final reply = Completer<http.Response>();
      final sent = Completer<void>();
      var logins = 0;
      var refreshes = 0;
      final api = MobileApi(Uri.parse('https://example.invalid'), AppRole.candidate,
        client: MockClient((r) async {
          if (r.url.path.endsWith('/login')) return session(AppRole.candidate, 'synthetic-${++logins}');
          if (r.url.path.endsWith('/refresh')) refreshes++;
          if (r.url.path.endsWith('/logout')) { sent.complete(); return reply.future; }
          expect(r.headers['Authorization'], 'Bearer synthetic-2');
          return http.Response('{}', 200, headers: {'content-type': 'application/json'});
        }));
      addTearDown(api.close);
      await api.login('first@example.invalid', 'fixture');
      final done = api.logout();
      final checked = status == 204 ? expectLater(done, completes) :
        expectLater(done, throwsA(isA<ApiFailure>().having((e) => e.status, 'status', status)));
      await sent.future;
      await api.login('second@example.invalid', 'fixture');
      reply.complete(http.Response('', status));
      await checked;
      expect(api.signedIn, isTrue);
      expect(refreshes, 0);
      await api.call('GetCurrentPublicSession');
    });
  }
}
