import 'package:flutter/material.dart';
import 'package:alrabee_design/integration/api.dart';
import 'package:alrabee_design/integration/live_app.dart';
import 'package:alrabee_design/admin.dart';

void main() => runApp(LiveApp(role: AppRole.admin, title: "الربيع — الإدارة", designs: adminScreens));
