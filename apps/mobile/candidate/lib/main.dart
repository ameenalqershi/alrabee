import 'package:flutter/material.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/candidate.dart';

void main() => runApp(LiveApp(role: AppRole.candidate, title: "الربيع — الباحث عن عمل", designs: candidateScreens));
