import 'dart:async';
import 'dart:convert';
import 'package:http/http.dart' as http;

part 'operations.g.dart';
typedef Json = Map<String, dynamic>;
enum AppRole { candidate, employer, admin }
enum SessionChange { signedIn, signedOut }

class Operation {
  final String method, path, scope, role, bodyKind;
  final List<int> success;
  final List<String> query, requiredHeaders;
  const Operation(this.method,this.path,this.scope,this.role,this.success,this.query,this.requiredHeaders,this.bodyKind);
}
class ApiFailure implements Exception {
  final int status;
  const ApiFailure(this.status);
  String get message => switch(status) {
    0 => 'تعذر الاتصال بالخادم', 400 => 'تحقق من البيانات المدخلة',
    401 => 'يرجى تسجيل الدخول مجدداً',403 => 'لا تملك صلاحية الوصول',
    404 => 'هذا المورد غير متاح',409 => 'تغيرت البيانات. أعد تحميلها قبل المحاولة',
    429 => 'محاولات كثيرة. حاول لاحقاً',503 => 'الخدمة غير متاحة مؤقتاً',
    _ => 'تعذر إتمام العملية',
  };
  @override String toString()=>message;
}
class MobileApi {
  final Uri base;
  final AppRole role;
  final http.Client _client;
  final DateTime Function() _clock;
  Timer? _expiryTimer;
  DateTime? _expiresAt;
  String? _sessionId, _userId;
  /// Identity of the signed-in account, as issued by the server.
  String? get userId => _userId;
  final _sessionChanges=StreamController<SessionChange>.broadcast();
  Stream<SessionChange> get sessionChanges=>_sessionChanges.stream;
  bool _closed=false;
  String? _access, _refresh;
  Future<void>? _refreshing;
  int _epoch=0;
  Set<String> _permissions={};
  bool hasPermission(String permission)=>role==AppRole.admin&&signedIn&&_permissions.contains(permission);
  bool get signedIn {checkSessionExpiry();return _access!=null;}
  void checkSessionExpiry(){
    if(_expiresAt!=null&&!_clock().isBefore(_expiresAt!))clearSession(ended:true);
  }
  MobileApi(this.base,this.role,{http.Client? client,bool allowLoopbackHttp=false,DateTime Function()? clock}):_client=client??http.Client(),_clock=clock??DateTime.now{
    final local=base.host=='127.0.0.1'||base.host=='localhost'||base.host=='::1';
    if(base.userInfo.isNotEmpty||(base.path.isNotEmpty&&base.path!='/')||base.hasQuery||base.hasFragment||!base.hasAuthority||
      (base.scheme!='https'&&!(allowLoopbackHttp&&local&&base.scheme=='http'))){
      throw ArgumentError('HTTPS API origin required');
    }
  }
  Future<void> login(String email,String password,{String? code}) async {
    clearSession();
    final staff=role==AppRole.admin;
    final epoch=_epoch;
    final response=await call(staff?'LoginStaff':'LoginPublicAccount',body:{'email':email,'password':password,if(staff)'code':code});
    if(epoch!=_epoch)throw const ApiFailure(401);
    _setSession(response);
    if(!_closed)_sessionChanges.add(SessionChange.signedIn);
  }
  void _setSession(dynamic response){
    final data=response as Json;
    final session=data['session'] as Json;
    if(role!=AppRole.admin && session['accountKind']!=(role==AppRole.candidate?'Candidate':'Employer')){
      clearSession();throw const ApiFailure(403);
    }
    final access=data['accessToken'];
    final expires=DateTime.tryParse(session['expiresAt'] is String?session['expiresAt'] as String:'');
    final sessionId=session['sessionId'],userId=session['userId'];
    final uuid=RegExp(r'^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$');
    if(access is! String||access.isEmpty||expires==null||!expires.isUtc||!expires.isAfter(_clock())||
      sessionId is! String||!uuid.hasMatch(sessionId)||userId is! String||!uuid.hasMatch(userId))throw const FormatException('Invalid session');
    if(_sessionId!=null&&(_sessionId!=sessionId||_userId!=userId))throw const FormatException('Session identity changed');
    if(role!=AppRole.admin){
      final accessExpiry=DateTime.tryParse(session['accessExpiresAt'] is String?session['accessExpiresAt'] as String:'');
      if(data['tokenType']!='Bearer'||data['refreshToken'] is! String||(data['refreshToken'] as String).isEmpty||
        accessExpiry==null||!accessExpiry.isUtc||!accessExpiry.isAfter(_clock())||accessExpiry.isAfter(expires))throw const FormatException('Invalid session');
    }else if(session['permissions'] is! List||(session['permissions'] as List).any((p)=>p is! String)){
      throw const FormatException('Invalid permissions');
    }
    _permissions=role==AppRole.admin?(session['permissions'] as List).cast<String>().toSet():{};
    _access=access; _refresh=role==AppRole.admin?null:data['refreshToken'] as String?;
    _sessionId=sessionId;_userId=userId;_expiresAt=expires;
    _expiryTimer?.cancel();
    _expiryTimer=Timer(expires.difference(_clock()),()=>clearSession(ended:true));
  }
  /// Whether the last session stopped on its own (expired, revoked or suspended) and
  /// not because the person signed out, so the application can explain it.
  bool sessionEnded=false;
  void clearSession({bool ended=false}){
    final wasSignedIn=_access!=null;
    if(wasSignedIn)sessionEnded=ended;
    _expiryTimer?.cancel();_expiryTimer=null;_expiresAt=null;_sessionId=null;_userId=null;
    _epoch++;_access=null;_refresh=null;_permissions={};_refreshing=null;
    if(wasSignedIn&&!_closed)_sessionChanges.add(SessionChange.signedOut);
  }
  void close(){
    if(_closed)return;
    _closed=true;clearSession();_client.close();unawaited(_sessionChanges.close());
  }
  Future<void> logout() async {
    final token=_access;
    // Invalidate local credentials and pending protected reads before network I/O.
    // The revocation request must never refresh or use a later account's token.
    clearSession();
    if(token==null||_closed)return;
    final op=operations[role==AppRole.admin?'LogoutStaff':'LogoutPublicSession']!;
    final request=http.Request(op.method,base.resolve(op.path))
      ..followRedirects=false
      ..headers.addAll({'Accept':'application/json','Authorization':'Bearer $token'});
    try {
      final response=await _client.send(request).timeout(const Duration(seconds:20));
      await response.stream.drain<void>().timeout(const Duration(seconds:20));
      if(!op.success.contains(response.statusCode))throw ApiFailure(response.statusCode);
    } on TimeoutException {
      throw const ApiFailure(0);
    } on http.ClientException {
      throw const ApiFailure(0);
    }
  }
  Future<void> _renew() async {
    final existing=_refreshing;
    if(existing!=null){await existing;return;}
    final token=_refresh;
    if(token==null)throw const ApiFailure(401);
    final epoch=_epoch;
    final f=()async{try{final next=await call('RefreshPublicSession',body:{'refreshToken':token});if(epoch!=_epoch)throw const ApiFailure(401);_setSession(next);}catch(_){if(epoch==_epoch)clearSession(ended:true);rethrow;}}();
    _refreshing=f;
    try{await f;}finally{if(identical(_refreshing,f))_refreshing=null;}
  }
  Future<dynamic> call(String id,{Map<String,String> path=const{},Map<String,dynamic> query=const{},Json? body,Map<String,String> headers=const{},List<int>? pdf,bool retryAuth=true}) async {
    if(_closed)throw const ApiFailure(401);
    checkSessionExpiry();
    final op=operations[id];
    if(op==null)throw ArgumentError('Unknown contract operation');
    if(op.role!='any'&&op.role!=role.name || op.scope=='staff'&&role!=AppRole.admin || op.scope=='public'&&role==AppRole.admin || role==AppRole.admin&&['LoginPublicAccount','RegisterAccount','RefreshPublicSession','ConfirmEmail','ResendVerification','RequestPasswordRecovery','CompletePasswordRecovery'].contains(id) || role!=AppRole.admin&&id=='LoginStaff')throw const ApiFailure(403);
    if(op.scope!='anonymous'&&_access==null)throw const ApiFailure(401);
    if(query.keys.any((k)=>!op.query.contains(k)))throw ArgumentError('Unknown query parameter');
    if(op.requiredHeaders.any((k)=>!headers.containsKey(k)||headers[k]!.isEmpty))throw ArgumentError('Missing contract header');
    if(op.bodyKind=='json'&&body==null || op.bodyKind=='pdf'&&pdf==null)throw ArgumentError('Missing request body');
    if(headers.keys.any((k)=>['authorization','cookie','host','content-type'].contains(k.toLowerCase())))throw ArgumentError('Reserved header');
    final sentToken=_access; final epoch=_epoch;
    final route=op.path.replaceAllMapped(RegExp(r'\{([^}]+)\}'),(m){
      final v=path[m[1]];if(v==null||!RegExp(r'^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$').hasMatch(v))throw ArgumentError('Invalid UUID route parameter');
      return Uri.encodeComponent(v);
    });
    final url=base.resolve(route).replace(queryParameters:query.isEmpty?null:query);
    final req=http.Request(op.method,url)..followRedirects=false;
    final document=const ['DownloadCandidateCv','DownloadStaffCv','DownloadApplicationCv'].contains(id);
    req.headers.addAll({'Accept':document?'application/pdf':'application/json',...headers,if(op.scope!='anonymous')'Authorization':'Bearer $_access'});
    if(body!=null){req.headers['Content-Type']='application/json';req.bodyBytes=utf8.encode(jsonEncode(body));}
    if(pdf!=null){req.headers['Content-Type']='application/pdf';req.bodyBytes=pdf;}
    http.Response res;
    try{res=await _client.send(req).then((response)async{
      if(!document)return http.Response.fromStream(response);
      const limit=5*1024*1024;
      final bytes=<int>[];
      await for(final chunk in response.stream){
        if(bytes.length+chunk.length>limit)throw const FormatException('Document exceeds limit');
        bytes.addAll(chunk);
      }
      return http.Response.bytes(bytes,response.statusCode,headers:response.headers,request:response.request);
    }).timeout(const Duration(seconds:20));}
    on TimeoutException{throw const ApiFailure(0);} on http.ClientException{throw const ApiFailure(0);}
    if(op.scope!='anonymous'&&epoch!=_epoch)throw const ApiFailure(401);
    if(res.statusCode==401&&op.scope=='public'&&retryAuth&&_refresh!=null){
      if(sentToken==_access)await _renew();
      if(epoch!=_epoch||!signedIn)throw const ApiFailure(401);
      return call(id,path:path,query:query,body:body,headers:headers,pdf:pdf,retryAuth:false);
    }
    if(res.statusCode==401&&op.scope!='anonymous'&&sentToken==_access)clearSession(ended:true);
    if(!op.success.contains(res.statusCode))throw ApiFailure(res.statusCode);
    if(document){if((res.headers['content-type']??'').split(';').first.trim().toLowerCase()!='application/pdf'||res.bodyBytes.length<5||String.fromCharCodes(res.bodyBytes.take(5))!='%PDF-')throw const FormatException('Invalid document');return res.bodyBytes;}
    if(res.bodyBytes.isEmpty)return null;
    if((res.headers['content-type']??'').contains('application/pdf'))return res.bodyBytes;
    return jsonDecode(utf8.decode(res.bodyBytes));
  }
  Future<Json> jobs({String? term,List<String> modes=const[],List<String> cities=const[],List<String> categories=const[],List<String> employment=const[],int? experienceYears,String? publishedSince,Json? cursor}) async => (await call('SearchPublicJobs',query:{
    if(term!=null&&term.trim().isNotEmpty)'q':term.trim(),if(modes.isNotEmpty)'workMode':modes,if(cities.isNotEmpty)'city':cities,if(categories.isNotEmpty)'category':categories,if(employment.isNotEmpty)'employmentType':employment,if(experienceYears!=null)'experienceYears':experienceYears.toString(),if(publishedSince!=null)'publishedSince':publishedSince,'limit':'20',
    if(cursor!=null)'beforePublishedAt':cursor['publishedAt'],if(cursor!=null)'beforeId':cursor['id'],
  })) as Json;
}
