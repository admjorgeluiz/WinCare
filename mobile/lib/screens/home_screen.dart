import 'dart:async';
import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../models/remote_pc.dart';
import '../services/pc_storage.dart';
import '../services/wincare_client.dart';
import 'diagnostics_sheet.dart';
import 'qr_scanner_screen.dart';
import 'remote_viewer_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  List<RemotePc> _pcs = [];
  bool _checking = false;
  Timer? _statusTimer;

  @override
  void initState() {
    super.initState();
    _loadPcs();
    _statusTimer = Timer.periodic(const Duration(seconds: 12), (_) => _refreshStatuses());
  }

  @override
  void dispose() {
    _statusTimer?.cancel();
    super.dispose();
  }

  Future<void> _loadPcs() async {
    final loaded = await PcStorage.load();
    if (!mounted) return;
    setState(() => _pcs = loaded);
    _refreshStatuses();
  }

  Future<void> _refreshStatuses() async {
    if (_checking || _pcs.isEmpty) return;
    setState(() => _checking = true);
    await Future.wait(_pcs.map((pc) async {
      final info = await WinCareClient.quickPing(pc.host, pc.port, pc.token);
      pc.isOnline = info != null;
      pc.remoteInfo = info;
    }));
    if (!mounted) return;
    setState(() => _checking = false);
  }

  Future<void> _addOrEditPc({RemotePc? existing}) async {
    final nameCtrl = TextEditingController(text: existing?.name ?? '');
    final groupCtrl = TextEditingController(text: existing?.group ?? 'Geral');
    final hostCtrl = TextEditingController(text: existing?.host ?? '');
    final portCtrl = TextEditingController(text: (existing?.port ?? 54890).toString());
    final tokenCtrl = TextEditingController(text: existing?.token ?? '');

    final saved = await showDialog<RemotePc>(
      context: context,
      builder: (ctx) => AlertDialog(
        backgroundColor: const Color(0xFF141923),
        title: Text(existing == null ? 'Adicionar PC' : 'Editar PC'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: nameCtrl,
                decoration: const InputDecoration(
                  labelText: 'Nome amigável',
                  hintText: 'Ex: Notebook Escritório',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: groupCtrl,
                decoration: const InputDecoration(
                  labelText: 'Grupo / Local',
                  hintText: 'Ex: Clínica 1',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: hostCtrl,
                decoration: const InputDecoration(
                  labelText: 'IP Tailscale / WireGuard ou Host',
                  hintText: 'Ex: 100.x.y.z',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: portCtrl,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(labelText: 'Porta TCP'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: tokenCtrl,
                decoration: const InputDecoration(
                  labelText: 'Token (16 caracteres)',
                  hintText: 'Copie do remote_config.ini',
                ),
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Cancelar'),
          ),
          FilledButton(
            onPressed: () {
              final host = hostCtrl.text.trim();
              final token = tokenCtrl.text.trim();
              if (host.isEmpty || token.isEmpty) return;
              final port = int.tryParse(portCtrl.text.trim()) ?? 54890;
              final name = nameCtrl.text.trim().isEmpty ? host : nameCtrl.text.trim();
              final group = groupCtrl.text.trim().isEmpty ? 'Geral' : groupCtrl.text.trim();
              Navigator.pop(
                ctx,
                RemotePc(
                  id: existing?.id ?? DateTime.now().microsecondsSinceEpoch.toString(),
                  name: name,
                  group: group,
                  host: host,
                  port: port,
                  token: token,
                ),
              );
            },
            child: const Text('Salvar'),
          ),
        ],
      ),
    );

    if (saved == null) return;
    setState(() {
      if (existing == null) {
        _pcs.add(saved);
      } else {
        final idx = _pcs.indexWhere((e) => e.id == existing.id);
        if (idx >= 0) _pcs[idx] = saved;
      }
    });
    await PcStorage.save(_pcs);
    _refreshStatuses();
  }

  Future<void> _deletePc(RemotePc pc) async {
    setState(() => _pcs.removeWhere((e) => e.id == pc.id));
    await PcStorage.save(_pcs);
  }

  void _openDiagnostics(RemotePc pc, DiagnosticKind kind) {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => DiagnosticsSheet(pc: pc, kind: kind),
    );
  }

  Future<void> _importFromJsonDialog() async {
    final ctrl = TextEditingController();
    final raw = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        backgroundColor: const Color(0xFF141923),
        title: const Text('Importar do PC (JSON)'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Cole o JSON copiado do WinCare (Copiar p/ Celular) ou do WinCare Suporte (Exportar Celular):',
              style: TextStyle(fontSize: 12, color: Colors.white70),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: ctrl,
              maxLines: 5,
              decoration: const InputDecoration(
                hintText: '[{"name":"PC-01","group":"Zelo","host":"100.x.y.z",...}]',
                border: OutlineInputBorder(),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () async {
              final data = await Clipboard.getData(Clipboard.kTextPlain);
              if (data?.text != null) ctrl.text = data!.text!;
            },
            child: const Text('Colar'),
          ),
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancelar')),
          FilledButton(onPressed: () => Navigator.pop(ctx, ctrl.text.trim()), child: const Text('Importar')),
        ],
      ),
    );

    if (raw == null || raw.isEmpty) return;
    await _importJsonPayload(raw);
  }

  Future<void> _scanQrAndImport() async {
    final raw = await Navigator.push<String>(
      context,
      MaterialPageRoute(builder: (_) => const QrScannerScreen()),
    );
    if (raw == null || raw.isEmpty) return;
    await _importJsonPayload(raw);
  }

  Future<void> _importJsonPayload(String raw) async {
    try {
      final decoded = jsonDecode(raw);
      final incoming = <RemotePc>[];
      if (decoded is List) {
        for (final item in decoded) {
          if (item is Map<String, dynamic>) incoming.add(RemotePc.fromJson(item));
        }
      } else if (decoded is Map<String, dynamic>) {
        incoming.add(RemotePc.fromJson(decoded));
      }

      int added = 0;
      for (final pc in incoming) {
        if (pc.host.isEmpty || pc.token.isEmpty) continue;
        final exists = _pcs.any((e) => e.host == pc.host && e.port == pc.port);
        if (!exists) {
          _pcs.add(pc);
          added++;
        }
      }

      if (added > 0) {
        setState(() {});
        await PcStorage.save(_pcs);
        _refreshStatuses();
      }
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('$added PC(s) importado(s) com sucesso!')),
        );
      }
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('JSON inválido. Verifique o texto copiado.')),
        );
      }
    }
  }

  void _connectRemote(RemotePc pc) {
    Navigator.push(
      context,
      MaterialPageRoute(builder: (_) => RemoteViewerScreen(pc: pc)),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Row(
          children: [
            Icon(Icons.desktop_windows_rounded, color: Color(0xFF38BDF8)),
            SizedBox(width: 10),
            Text('WinCare Suporte', style: TextStyle(fontWeight: FontWeight.w600)),
          ],
        ),
        actions: [
          IconButton(
            tooltip: 'Escanear QR Code',
            onPressed: _scanQrAndImport,
            icon: const Icon(Icons.qr_code_scanner_rounded),
          ),
          IconButton(
            tooltip: 'Importar PCs (JSON)',
            onPressed: _importFromJsonDialog,
            icon: const Icon(Icons.download_rounded),
          ),
          IconButton(
            tooltip: 'Atualizar status',
            onPressed: _checking ? null : _refreshStatuses,
            icon: _checking
                ? const SizedBox(
                    width: 18,
                    height: 18,
                    child: CircularProgressIndicator(strokeWidth: 2, color: Color(0xFF38BDF8)),
                  )
                : const Icon(Icons.refresh),
          ),
        ],
      ),
      body: _pcs.isEmpty
          ? _buildEmptyState()
          : RefreshIndicator(
              onRefresh: _refreshStatuses,
              child: ListView.separated(
                padding: const EdgeInsets.fromLTRB(16, 12, 16, 88),
                itemCount: _pcs.length,
                separatorBuilder: (_, __) => const SizedBox(height: 12),
                itemBuilder: (_, i) => _buildPcCard(_pcs[i]),
              ),
            ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => _addOrEditPc(),
        icon: const Icon(Icons.add),
        label: const Text('Adicionar PC'),
      ),
    );
  }

  Widget _buildEmptyState() {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.devices_other, size: 64, color: Colors.white24),
            const SizedBox(height: 14),
            const Text(
              'Nenhuma máquina cadastrada',
              style: TextStyle(fontSize: 18, fontWeight: FontWeight.w600),
            ),
            const SizedBox(height: 8),
            const Text(
              'Conecte o celular na sua VPN (Tailscale ou WireGuard) e adicione um PC com o WinCare instalado.',
              textAlign: TextAlign.center,
              style: TextStyle(color: Colors.white60),
            ),
            const SizedBox(height: 20),
            FilledButton.icon(
              onPressed: () => _addOrEditPc(),
              icon: const Icon(Icons.add),
              label: const Text('Adicionar primeiro PC'),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildPcCard(RemotePc pc) {
    final online = pc.isOnline == true;
    final statusColor = pc.isOnline == null
        ? Colors.amber
        : (online ? const Color(0xFF22C55E) : const Color(0xFF64748B));
    final statusLabel = pc.isOnline == null
        ? 'Verificando...'
        : (online ? 'Online' : 'Offline');

    return Card(
      color: const Color(0xFF141923),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: BorderSide(color: online ? const Color(0x4422C55E) : Colors.white10),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(16),
        onTap: () => _connectRemote(pc),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Container(
                    width: 42,
                    height: 42,
                    decoration: BoxDecoration(
                      color: const Color(0xFF1E293B),
                      borderRadius: BorderRadius.circular(12),
                    ),
                    child: const Icon(Icons.computer, color: Color(0xFF38BDF8)),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          pc.name,
                          style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600),
                        ),
                        const SizedBox(height: 2),
                        Text(
                          '${pc.host}:${pc.port}',
                          style: const TextStyle(fontSize: 12.5, color: Colors.white54),
                        ),
                      ],
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                    decoration: BoxDecoration(
                      color: statusColor.withValues(alpha: 0.15),
                      borderRadius: BorderRadius.circular(20),
                    ),
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Container(
                          width: 7,
                          height: 7,
                          decoration: BoxDecoration(color: statusColor, shape: BoxShape.circle),
                        ),
                        const SizedBox(width: 6),
                        Text(statusLabel, style: TextStyle(fontSize: 12, color: statusColor)),
                      ],
                    ),
                  ),
                  PopupMenuButton<String>(
                    color: const Color(0xFF1E2636),
                    onSelected: (v) {
                      if (v == 'edit') _addOrEditPc(existing: pc);
                      if (v == 'delete') _deletePc(pc);
                    },
                    itemBuilder: (_) => const [
                      PopupMenuItem(value: 'edit', child: Text('Editar')),
                      PopupMenuItem(value: 'delete', child: Text('Remover')),
                    ],
                  ),
                ],
              ),
              const SizedBox(height: 14),
              Row(
                children: [
                  Expanded(
                    child: FilledButton.icon(
                      onPressed: () => _connectRemote(pc),
                      icon: const Icon(Icons.cast_connected, size: 18),
                      label: const Text('Conectar'),
                    ),
                  ),
                  const SizedBox(width: 8),
                  OutlinedButton.icon(
                    onPressed: () => _openDiagnostics(pc, DiagnosticKind.xray),
                    icon: const Icon(Icons.monitor_heart_outlined, size: 18),
                    label: const Text('Raio-X'),
                  ),
                  const SizedBox(width: 8),
                  OutlinedButton.icon(
                    onPressed: () => _openDiagnostics(pc, DiagnosticKind.temp),
                    icon: const Icon(Icons.thermostat, size: 18),
                    label: const Text('Temp'),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
