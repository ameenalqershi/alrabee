import 'package:flutter/material.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/employer.dart';

void main() => runApp(LiveApp(role: AppRole.employer, title: "الربيع — صاحب العمل", designs: employerScreens));
