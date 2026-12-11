import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../models/remote_pc.dart';
import '../services/wincare_client.dart';

enum DiagnosticKind { xray, temp }

class DiagnosticsSheet extends StatefulWidget {
  final RemotePc pc;
  final DiagnosticKind kind;

  const DiagnosticsSheet({
    super.key,
    required this.pc,
    required this.kind,
  });

  @override
  State<DiagnosticsSheet> createState() => _DiagnosticsSheetState();
}

class _DiagnosticsSheetState extends State<DiagnosticsSheet> {
  bool _loading = true;
  String? _content;
  String? _error;

  @override
  void initState() {
    super.initState();
    _fetch();
  }

  Future<void> _fetch() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    final client = WinCareClient();
    try {
      await client.connect(widget.pc.host, widget.pc.port, widget.pc.token);
      final text = widget.kind == DiagnosticKind.xray
          ? await client.requestXray()
          : await client.requestTemp();
      if (!mounted) return;
      setState(() {
        _content = text;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.toString().replaceFirst('Exception: ', '');
        _loading = false;
      });
    } finally {
      await client.disconnect();
    }
  }

  @override
  Widget build(BuildContext context) {
    final isXray = widget.kind == DiagnosticKind.xray;
    final title = isXray ? 'Raio-X Remoto' : 'Temperaturas Remotas';

    return SafeArea(
      child: Container(
        constraints: BoxConstraints(
          maxHeight: MediaQuery.of(context).size.height * 0.82,
        ),
        padding: const EdgeInsets.fromLTRB(20, 14, 20, 20),
        decoration: const BoxDecoration(
          color: Color(0xFF141923),
          borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Center(
              child: Container(
                width: 40,
                height: 4,
                margin: const EdgeInsets.only(bottom: 14),
                decoration: BoxDecoration(
                  color: Colors.white24,
                  borderRadius: BorderRadius.circular(2),
                ),
              ),
            ),
            Row(
              children: [
                Icon(
                  isXray ? Icons.monitor_heart_outlined : Icons.thermostat,
                  color: isXray ? const Color(0xFF38BDF8) : const Color(0xFFF59E0B),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        title,
                        style: const TextStyle(
                          fontSize: 17,
                          fontWeight: FontWeight.w600,
                          color: Colors.white,
                        ),
                      ),
                      Text(
                        '${widget.pc.name} (${widget.pc.host})',
                        style: const TextStyle(fontSize: 12, color: Colors.white60),
                      ),
                    ],
                  ),
                ),
                IconButton(
                  tooltip: 'Atualizar',
                  onPressed: _loading ? null : _fetch,
                  icon: const Icon(Icons.refresh, color: Colors.white70),
                ),
                if (_content != null)
                  IconButton(
                    tooltip: 'Copiar',
                    onPressed: () {
                      Clipboard.setData(ClipboardData(text: _content!));
                      ScaffoldMessenger.of(context).showSnackBar(
                        const SnackBar(content: Text('Copiado para a área de transferência')),
                      );
                    },
                    icon: const Icon(Icons.copy, color: Colors.white70),
                  ),
              ],
            ),
            const Divider(color: Colors.white12, height: 22),
            if (_loading)
              const Padding(
                padding: EdgeInsets.symmetric(vertical: 48),
                child: Column(
                  children: [
                    CircularProgressIndicator(color: Color(0xFF38BDF8)),
                    SizedBox(height: 14),
                    Text(
                      'Consultando agente silenciosamente...',
                      style: TextStyle(color: Colors.white60),
                    ),
                  ],
                ),
              )
            else if (_error != null)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: 32),
                child: Column(
                  children: [
                    const Icon(Icons.error_outline, color: Color(0xFFEF4444), size: 38),
                    const SizedBox(height: 10),
                    Text(
                      _error!,
                      textAlign: TextAlign.center,
                      style: const TextStyle(color: Color(0xFFFCA5A5)),
                    ),
                  ],
                ),
              )
            else
              Flexible(
                child: SingleChildScrollView(
                  child: Container(
                    padding: const EdgeInsets.all(14),
                    decoration: BoxDecoration(
                      color: const Color(0xFF0B0F17),
                      borderRadius: BorderRadius.circular(12),
                      border: Border.all(color: Colors.white10),
                    ),
                    child: SelectableText(
                      _content ?? '',
                      style: const TextStyle(
                        fontFamily: 'monospace',
                        fontSize: 12.5,
                        height: 1.45,
                        color: Color(0xFFE2E8F0),
                      ),
                    ),
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}
