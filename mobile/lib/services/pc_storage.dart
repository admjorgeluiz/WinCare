import 'dart:convert';
import 'package:shared_preferences/shared_preferences.dart';
import '../models/remote_pc.dart';

class PcStorage {
  static const _key = 'wincare_remote_pcs_v1';

  static Future<List<RemotePc>> load() async {
    final prefs = await SharedPreferences.getInstance();
    final raw = prefs.getString(_key);
    if (raw == null || raw.isEmpty) return [];
    try {
      final list = jsonDecode(raw) as List<dynamic>;
      return list
          .whereType<Map<String, dynamic>>()
          .map(RemotePc.fromJson)
          .toList();
    } catch (_) {
      return [];
    }
  }

  static Future<void> save(List<RemotePc> pcs) async {
    final prefs = await SharedPreferences.getInstance();
    final raw = jsonEncode(pcs.map((e) => e.toJson()).toList());
    await prefs.setString(_key, raw);
  }
}
