// Opt-in end-to-end check of the mobile API layer against a running development
// backend. It is skipped unless ALRABEE_LIVE_API is set, so CI and offline runs
// are unaffected. All accounts and files it creates are synthetic.
//
//   ALRABEE_LIVE_API=https://127.0.0.1:8443 \
//   ALRABEE_LIVE_CA=/path/to/dev/ca.crt \
//   ALRABEE_LIVE_MAILPIT=http://127.0.0.1:8025 \
//   ALRABEE_LIVE_ADMIN=/path/to/e2e-admin.json \
//   flutter test --no-pub test/live
@TestOn('vm')
library;

import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/io_client.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/account.dart';
import 'package:alrabee_design/integration/admin_console.dart';
import 'package:alrabee_design/integration/display.dart';
import 'package:alrabee_design/integration/employer.dart';
import 'package:alrabee_design/integration/recruitment.dart';
import 'package:alrabee_design/integration/workflow.dart';

final env = Platform.environment;
final origin = env['ALRABEE_LIVE_API'];

void main() {
  if (origin == null || origin!.isEmpty) {
    test('live journey (set ALRABEE_LIVE_API to run)', () {}, skip: true);
    return;
  }
  final base = Uri.parse(origin!);
  final mailpit = Uri.parse(env['ALRABEE_LIVE_MAILPIT'] ?? 'http://127.0.0.1:8025');
  final admin = jsonDecode(File(env['ALRABEE_LIVE_ADMIN']!).readAsStringSync()) as Json;
  final run = DateTime.now().millisecondsSinceEpoch.toRadixString(36);
  const password = 'Synthetic-Pass-2026!';

  http.Client client() {
    final ctx = SecurityContext(withTrustedRoots: true);
    final ca = env['ALRABEE_LIVE_CA'];
    if (ca != null) ctx.setTrustedCertificates(ca);
    return IOClient(HttpClient(context: ctx));
  }

  final plain = http.Client();
  Future<String> mailToken(String to, DateTime since) async {
    for (var i = 0; i < 40; i++) {
      final list = jsonDecode((await plain.get(mailpit.replace(path: '/api/v1/search', queryParameters: {'query': 'to:"$to"'}))).body) as Json;
      final hit = ((list['messages'] as List?) ?? []).cast<Json>().where((m) => DateTime.parse(m['Created'] as String).isAfter(since.subtract(const Duration(seconds: 2)))).firstOrNull;
      if (hit != null) {
        final msg = jsonDecode((await plain.get(mailpit.replace(path: '/api/v1/message/${hit['ID']}'))).body) as Json;
        return (msg['Text'] as String).split(RegExp(r'\r?\n'))[1].trim();
      }
      await Future<void>.delayed(const Duration(milliseconds: 500));
    }
    throw StateError('no mail for $to');
  }

  Future<MobileApi> signUp(AppRole role, String email, String name) async {
    final api = MobileApi(base, role, client: client());
    final since = DateTime.now().toUtc();
    await api.call(accountOperation(AccountMode.register), body: accountPayload(AccountMode.register, role, email: email, name: name, phone: '+967771000000', password: password));
    final token = await mailToken(email, since);
    await api.call(accountOperation(AccountMode.confirm), body: accountPayload(AccountMode.confirm, role, token: token, password: password));
    await api.login(email, password);
    expect(api.signedIn, isTrue);
    return api;
  }

  late MobileApi employer, staff, candidate;
  late String orgId, staffingId, jobId, applicationId, interviewId;
  final title = 'مطور تطبيقات جوال $run';

  test('employer registers, adds an organization and submits a staffing request', () async {
    employer = await signUp(AppRole.employer, 'mob.emp.$run@example.test', 'جهة تجريبية $run');
    final org = await employer.call('CreateEmployerOrganization', body: organizationPayload(name: 'شركة الجوال $run', email: 'hr.$run@example.test', phone: '+967771000001', city: 'صنعاء', website: 'https://example.test')) as Json;
    orgId = org['id'] as String;
    expect(org['status'], 'Pending');
    final receipt = await employer.call('SubmitStaffing', headers: {'Idempotency-Key': 'mob-$run-0001'}, body: {
      'organizationId': orgId,
      'details': {'title': title, 'headcount': 2, 'city': 'صنعاء', 'employmentType': 'FullTime', 'requirements': 'خبرة في Flutter وربط الواجهات البرمجية.', 'workMode': 'OnSite'},
    }) as Json;
    staffingId = receipt['id'] as String;
    final again = await employer.call('SubmitStaffing', headers: {'Idempotency-Key': 'mob-$run-0001'}, body: {
      'organizationId': orgId,
      'details': {'title': title, 'headcount': 2, 'city': 'صنعاء', 'employmentType': 'FullTime', 'requirements': 'خبرة في Flutter وربط الواجهات البرمجية.', 'workMode': 'OnSite'},
    }) as Json;
    expect(again['id'], staffingId, reason: 'idempotent retry must not duplicate the request');
    final list = records(await employer.call('ListEmployerStaffing'));
    expect(list.map((r) => r['id']), contains(staffingId));
    await employer.call('ReadEmployerDashboard');
    final msg = MessageDraft('هل يمكن البدء الشهر القادم؟');
    await employer.call(messageOperation(AppRole.employer, send: true), path: {'id': staffingId}, body: msg.payload);
  });

  test('staff verifies the organization, approves the request and publishes a job', () async {
    staff = MobileApi(base, AppRole.admin, client: client());
    await staff.login(admin['email'] as String, admin['password'] as String, code: totp(admin['seed'] as String));
    expect(staff.hasPermission('ReviewStaffing'), isTrue);
    await staff.call('ReadStaffDashboard');

    final orgs = <Json>[];
    Map<String, dynamic> q = {};
    for (var i = 0; i < 20; i++) {
      final page = await staff.call('ListStaffOrganizations', query: q);
      orgs.addAll(records(page));
      final next = consoleNext('organizations', page);
      if (next == null || orgs.any((o) => o['id'] == orgId)) break;
      q = next;
    }
    final org = orgs.firstWhere((o) => o['id'] == orgId);
    await staff.call('ReviewStaffOrganization', path: {'id': orgId}, body: consoleDecision('organizationDecision', org, 'Verified', 'تم التحقق من السجل التجاري'));

    var request = await staff.call('ReadStaffStaffing', path: {'id': staffingId}) as Json;
    for (final command in workflowCommands(WorkflowKind.staffing, AppRole.admin, request['status'] as String).take(1)) {
      expect(command, 'BeginReview');
      request = await staff.call('DecideStaffing', path: {'id': staffingId}, body: transitionPayload(WorkflowKind.staffing, request, command, 'بدء دراسة الاحتياج')) as Json;
    }
    request = await staff.call('ReadStaffStaffing', path: {'id': staffingId}) as Json;
    expect(workflowCommands(WorkflowKind.staffing, AppRole.admin, request['status'] as String), contains('Approve'));
    await staff.call('DecideStaffing', path: {'id': staffingId}, body: transitionPayload(WorkflowKind.staffing, request, 'Approve', 'احتياج مكتمل'));
    final incoming = await staff.call('ReadIncomingMessages');
    expect(jsonEncode(incoming), contains('الشهر القادم'));

    final job = await staff.call('CreateStaffJob', body: {
      'staffingRequestId': staffingId,
      'details': {'title': title, 'description': 'نبحث عن مطور تطبيقات جوال لبناء تطبيقات Flutter.', 'city': 'صنعاء', 'employmentType': 'FullTime', 'category': null, 'minimumExperienceYears': 2, 'workMode': 'OnSite', 'expiresAt': null},
      'reason': 'إعداد إعلان من الاحتياج المعتمد',
    }) as Json;
    jobId = job['id'] as String;
    for (final command in ['SubmitForPublication', 'Publish']) {
      final current = await staff.call('ReadStaffJob', path: {'id': jobId}) as Json;
      expect(workflowCommands(WorkflowKind.job, AppRole.admin, current['status'] as String), contains(command));
      await staff.call('DecideStaffJob', path: {'id': jobId}, body: transitionPayload(WorkflowKind.job, current, command, 'مراجعة الإعلان'));
    }
    expect((await staff.call('ReadStaffJob', path: {'id': jobId}) as Json)['status'], 'Published');
  });

  test('candidate finds the anonymous job, uploads a CV and applies', () async {
    candidate = await signUp(AppRole.candidate, 'mob.cand.$run@example.test', 'مرشح تجريبي $run');
    final found = records(await candidate.jobs(term: run));
    final hit = found.firstWhere((j) => j['id'] == jobId);
    expect(jsonEncode(hit), isNot(contains('شركة الجوال')), reason: 'employer must stay confidential');
    await candidate.call('ReadPublicJob', path: {'id': jobId});
    await candidate.call('SaveJob', path: {'id': jobId});
    expect(records(await candidate.call('ListSavedJobs')).map((j) => j['id'] ?? j['jobId']), contains(jobId));

    var cv = await candidate.call('UploadCandidateCv', headers: {'X-File-Name': Uri.encodeComponent('سيرة $run.pdf')}, pdf: syntheticPdf()) as Json;
    for (var i = 0; i < 20 && cv['status'] != 'Clean'; i++) {
      await Future<void>.delayed(const Duration(milliseconds: 500));
      cv = records(await candidate.call('ListCandidateCvs')).firstWhere((c) => c['id'] == cv['id']);
    }
    expect(cv['status'], 'Clean');
    final pdf = await candidate.call('DownloadCandidateCv', path: {'id': cv['id'] as String});
    expect(pdf, isA<List<int>>());

    final receipt = await candidate.call('SubmitApplication', path: {'id': jobId}, body: {'documentId': cv['id'], 'consentVersion': 'cv-sharing-v1', 'coverLetter': 'أتطلع للانضمام.'}) as Json;
    applicationId = (receipt['applicationId'] ?? receipt['id']) as String;
    final mine = records(await candidate.call('ListCandidateApplications'));
    expect(mine.map((a) => a['id'] ?? a['applicationId']), contains(applicationId));
  });

  test('staff reviews, evaluates and invites; candidate confirms; staff accepts', () async {
    final candidates = records(await staff.call('ListStaffCandidates', path: {'job': jobId}, query: candidateQuery(null, null)));
    var row = candidates.firstWhere((c) => c['applicationId'] == applicationId);
    expect(staffApplicationCommands(row['status'] as String), ['BeginReview']);
    await staff.call('DecideStaffApplication', path: {'id': applicationId}, body: staffDecisionPayload(row, 'BeginReview', 'فرز أولي'));
    row = await staff.call('ReadStaffApplication', path: {'id': applicationId}) as Json;
    row['status'] = row['status'] ?? 'Review';
    final evaluation = evaluationPayload(row, messageUuid(), 'مرشح مناسب تقنياً');
    await staff.call('SaveStaffEvaluation', path: {'job': jobId, 'application': applicationId}, body: evaluation);
    row = await staff.call('ReadStaffApplication', path: {'id': applicationId}) as Json;
    await staff.call('DecideStaffApplication', path: {'id': applicationId}, body: staffDecisionPayload(row, 'MarkInterview', 'اجتاز الفرز'));

    final start = DateTime.now().toUtc().add(const Duration(days: 3));
    final stamp = '${start.toIso8601String().substring(0, 19)}Z';
    final invite = invitePayload(id: messageUuid(), timestamp: stamp, zone: 'Etc/UTC', minutes: 45, mode: 'Remote', instructions: 'رابط الاجتماع يُرسل قبل الموعد.', now: DateTime.now());
    final r = await staff.call('InviteInterview', path: {'id': applicationId}, body: invite) as Json;
    interviewId = r['id'] as String;

    final interviews = records(await candidate.call('ReadCandidateInterviews', path: {'id': applicationId}));
    final interview = interviews.firstWhere((i) => i['id'] == interviewId);
    expect(interviewCommands(AppRole.candidate, interview, 'Interview', DateTime.now()), containsAll(['Confirm', 'Decline']));
    await candidate.call('RespondInterview', path: {'id': applicationId, 'interview': interviewId}, body: {'revision': interview['revision'], 'command': 'Confirm'});

    row = await staff.call('ReadStaffApplication', path: {'id': applicationId}) as Json;
    await staff.call('DecideStaffApplication', path: {'id': applicationId}, body: staffDecisionPayload(row, 'Accept', 'اجتاز المقابلة'));
    final mine = await candidate.call('ReadCandidateApplication', path: {'id': applicationId}) as Json;
    expect(mine['status'], 'Accepted');
    final notes = records(await candidate.call('ListNotifications'));
    expect(notes, isNotEmpty);
  });

  test('sessions end cleanly', () async {
    for (final api in [employer, candidate, staff]) {
      await api.logout();
      expect(api.signedIn, isFalse);
      await expectLater(api.call('ListNotifications'), throwsA(isA<ApiFailure>()));
      api.close();
    }
    plain.close();
  });
}

Uint8List syntheticPdf() => Uint8List.fromList(utf8.encode(
    '%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n'
    '3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 144]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n'));

/// RFC 6238 TOTP (SHA-1, 30 s, 6 digits) for the synthetic development admin only.
String totp(String seedHex, [DateTime? at]) {
  final key = [for (var i = 0; i < seedHex.length; i += 2) int.parse(seedHex.substring(i, i + 2), radix: 16)];
  final counter = (at ?? DateTime.now()).millisecondsSinceEpoch ~/ 30000;
  final msg = ByteData(8)..setUint64(0, counter);
  final h = hmacSha1(key, msg.buffer.asUint8List());
  final o = h[19] & 15;
  final v = ((h[o] & 0x7f) << 24) | (h[o + 1] << 16) | (h[o + 2] << 8) | h[o + 3];
  return (v % 1000000).toString().padLeft(6, '0');
}

List<int> hmacSha1(List<int> key, List<int> message) {
  var k = key.length > 64 ? sha1(key) : key;
  k = [...k, ...List.filled(64 - k.length, 0)];
  final inner = sha1([...k.map((b) => b ^ 0x36), ...message]);
  return sha1([...k.map((b) => b ^ 0x5c), ...inner]);
}

List<int> sha1(List<int> data) {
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
      e = d; d = cc; cc = rotl(b, 30); b = a; a = t;
    }
    h0 = (h0 + a) & 0xffffffff; h1 = (h1 + b) & 0xffffffff; h2 = (h2 + cc) & 0xffffffff; h3 = (h3 + d) & 0xffffffff; h4 = (h4 + e) & 0xffffffff;
  }
  return [for (final h in [h0, h1, h2, h3, h4]) for (var i = 3; i >= 0; i--) (h >> (i * 8)) & 0xff];
}
