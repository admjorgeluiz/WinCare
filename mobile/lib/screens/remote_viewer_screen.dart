import 'dart:async';
import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../models/remote_pc.dart';
import '../services/wincare_client.dart';

enum InputMode { trackpad, directTouch }

class RemoteViewerScreen extends StatefulWidget {
  final RemotePc pc;

  const RemoteViewerScreen({super.key, required this.pc});

  @override
  State<RemoteViewerScreen> createState() => _RemoteViewerScreenState();
}

class _RemoteViewerScreenState extends State<RemoteViewerScreen> {
  final WinCareClient _client = WinCareClient();
  final TransformationController _transformCtrl = TransformationController();
  final TextEditingController _kbdCtrl = TextEditingController();
  final FocusNode _kbdFocus = FocusNode();

  bool _connecting = true;
  bool _running = false;
  String? _error;

  Uint8List? _frameBytes;
  int _remoteW = 1920;
  int _remoteH = 1080;

  // Cursor virtual (coordenadas da tela remota)
  double _cursorX = 960;
  double _cursorY = 540;

  InputMode _inputMode = InputMode.trackpad;
  int _quality = 45; // 35=Rápido, 55=Balanceado, 80=Alta
  bool _toolbarVisible = true;
  bool _specialKeysVisible = false;
  bool _ctrlHeld = false;
  bool _altHeld = false;
  bool _shiftHeld = false;

  String _prevText = '';

  @override
  void initState() {
    super.initState();
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.immersiveSticky);
    SystemChrome.setPreferredOrientations([
      DeviceOrientation.landscapeLeft,
      DeviceOrientation.landscapeRight,
      DeviceOrientation.portraitUp,
    ]);
    _startSession();
  }

  @override
  void dispose() {
    _running = false;
    _client.disconnect();
    _transformCtrl.dispose();
    _kbdCtrl.dispose();
    _kbdFocus.dispose();
    SystemChrome.setEnabledSystemUIMode(SystemUiMode.edgeToEdge);
    SystemChrome.setPreferredOrientations([DeviceOrientation.portraitUp]);
    super.dispose();
  }

  Future<void> _startSession() async {
    setState(() {
      _connecting = true;
      _error = null;
    });

    try {
      await _client.connect(widget.pc.host, widget.pc.port, widget.pc.token);
      if (!mounted) return;
      setState(() {
        _connecting = false;
        _running = true;
      });
      _frameLoop();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _connecting = false;
        _error = e.toString().replaceFirst('Exception: ', '');
      });
    }
  }

  Future<void> _frameLoop() async {
    while (_running && mounted && _client.isConnected) {
      try {
        final frame = await _client.requestFrame(quality: _quality);
        if (!mounted || !_running) break;
        setState(() {
          _remoteW = frame.width;
          _remoteH = frame.height;
          _frameBytes = frame.jpegBytes;
          _cursorX = _cursorX.clamp(0, _remoteW.toDouble());
          _cursorY = _cursorY.clamp(0, _remoteH.toDouble());
        });
      } catch (e) {
        if (!mounted || !_running) break;
        setState(() {
          _error = 'Conexão perdida: ${e.toString().replaceFirst('Exception: ', '')}';
          _running = false;
        });
        break;
      }
      await Future.delayed(const Duration(milliseconds: 60));
    }
  }

  void _moveCursor(double dx, double dy) {
    setState(() {
      _cursorX = (_cursorX + dx).clamp(0, _remoteW.toDouble());
      _cursorY = (_cursorY + dy).clamp(0, _remoteH.toDouble());
    });
    _client.sendMouse(0, _cursorX.round(), _cursorY.round());
  }

  void _leftClick() {
    final x = _cursorX.round();
    final y = _cursorY.round();
    _client.sendMouse(1, x, y);
    _client.sendMouse(2, x, y);
  }

  void _rightClick() {
    final x = _cursorX.round();
    final y = _cursorY.round();
    _client.sendMouse(3, x, y);
    _client.sendMouse(4, x, y);
  }

  void _scroll(int delta) {
    _client.sendMouse(7, _cursorX.round(), _cursorY.round(), delta: delta);
  }

  void _handleDirectTap(TapUpDetails details, BoxConstraints constraints) {
    if (_inputMode != InputMode.directTouch) {
      _leftClick();
      return;
    }
    final pt = _localToRemote(details.localPosition, constraints);
    if (pt == null) return;
    setState(() {
      _cursorX = pt.dx;
      _cursorY = pt.dy;
    });
    _leftClick();
  }

  Offset? _localToRemote(Offset localPos, BoxConstraints constraints) {
    final viewW = constraints.maxWidth;
    final viewH = constraints.maxHeight;
    if (viewW <= 0 || viewH <= 0 || _remoteW <= 0 || _remoteH <= 0) return null;

    final remoteAspect = _remoteW / _remoteH;
    final viewAspect = viewW / viewH;

    double drawW, drawH, offsetX, offsetY;
    if (viewAspect > remoteAspect) {
      drawH = viewH;
      drawW = drawH * remoteAspect;
      offsetX = (viewW - drawW) / 2;
      offsetY = 0;
    } else {
      drawW = viewW;
      drawH = drawW / remoteAspect;
      offsetX = 0;
      offsetY = (viewH - drawH) / 2;
    }

    final rx = ((localPos.dx - offsetX) / drawW) * _remoteW;
    final ry = ((localPos.dy - offsetY) / drawH) * _remoteH;
    return Offset(
      rx.clamp(0, _remoteW.toDouble()),
      ry.clamp(0, _remoteH.toDouble()),
    );
  }

  void _onKeyboardChanged(String value) {
    if (value.length < _prevText.length) {
      _client.tapKey(0x08); // VK_BACK
    } else if (value.length > _prevText.length) {
      final ch = value.substring(value.length - 1);
      _sendCharacter(ch);
    }
    _prevText = value;
  }

  void _sendCharacter(String ch) {
    if (ch == '\n') {
      _client.tapKey(0x0D); // VK_RETURN
      return;
    }
    if (ch == ' ') {
      _client.tapKey(0x20); // VK_SPACE
      return;
    }
    final upper = ch.toUpperCase();
    final code = upper.codeUnitAt(0);
    final needsShift = (ch != ch.toLowerCase()) && (ch == upper);

    if ((code >= 0x41 && code <= 0x5A) || (code >= 0x30 && code <= 0x39)) {
      if (needsShift) _client.sendKey(0x10, true);
      _client.tapKey(code);
      if (needsShift) _client.sendKey(0x10, false);
      return;
    }

    const punctuation = <String, int>{
      '.': 0xBE,
      ',': 0xBC,
      '-': 0xBD,
      '=': 0xBB,
      ';': 0xBA,
      '/': 0xBF,
    };
    final vk = punctuation[ch];
    if (vk != null) {
      _client.tapKey(vk);
    }
  }

  void _toggleModifier(String name, int vk) {
    setState(() {
      if (name == 'ctrl') {
        _ctrlHeld = !_ctrlHeld;
        _client.sendKey(vk, _ctrlHeld);
      } else if (name == 'alt') {
        _altHeld = !_altHeld;
        _client.sendKey(vk, _altHeld);
      } else if (name == 'shift') {
        _shiftHeld = !_shiftHeld;
        _client.sendKey(vk, _shiftHeld);
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      body: Stack(
        children: [
          // Campo oculto para capturar teclado virtual do Android
          Positioned(
            left: -1000,
            top: -1000,
            width: 1,
            height: 1,
            child: TextField(
              controller: _kbdCtrl,
              focusNode: _kbdFocus,
              autocorrect: false,
              enableSuggestions: false,
              onChanged: _onKeyboardChanged,
              onSubmitted: (_) => _client.tapKey(0x0D),
            ),
          ),

          // Área da tela remota
          if (_connecting)
            const Center(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  CircularProgressIndicator(color: Color(0xFF38BDF8)),
                  SizedBox(height: 14),
                  Text('Conectando ao agente WinCare...', style: TextStyle(color: Colors.white70)),
                ],
              ),
            )
          else if (_error != null)
            Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    const Icon(Icons.wifi_off, color: Color(0xFFEF4444), size: 48),
                    const SizedBox(height: 12),
                    Text(
                      _error!,
                      textAlign: TextAlign.center,
                      style: const TextStyle(color: Colors.white70),
                    ),
                    const SizedBox(height: 18),
                    Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        OutlinedButton(
                          onPressed: () => Navigator.pop(context),
                          child: const Text('Voltar'),
                        ),
                        const SizedBox(width: 12),
                        FilledButton(
                          onPressed: _startSession,
                          child: const Text('Reconectar'),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            )
          else
            LayoutBuilder(
              builder: (context, constraints) {
                return InteractiveViewer(
                  transformationController: _transformCtrl,
                  minScale: 1.0,
                  maxScale: 4.0,
                  panEnabled: _inputMode == InputMode.directTouch,
                  child: GestureDetector(
                    behavior: HitTestBehavior.opaque,
                    onTapUp: (d) => _handleDirectTap(d, constraints),
                    onDoubleTap: () {
                      _leftClick();
                      Future.delayed(const Duration(milliseconds: 60), _leftClick);
                    },
                    onLongPress: _rightClick,
                    onPanUpdate: _inputMode == InputMode.trackpad
                        ? (d) => _moveCursor(d.delta.dx * 1.8, d.delta.dy * 1.8)
                        : null,
                    child: Stack(
                      fit: StackFit.expand,
                      children: [
                        if (_frameBytes != null)
                          Image.memory(
                            _frameBytes!,
                            gaplessPlayback: true,
                            fit: BoxFit.contain,
                            filterQuality: FilterQuality.low,
                          )
                        else
                          const Center(
                            child: CircularProgressIndicator(color: Color(0xFF38BDF8)),
                          ),
                        if (_inputMode == InputMode.trackpad)
                          _buildVirtualCursor(constraints),
                      ],
                    ),
                  ),
                );
              },
            ),

          // Barra flutuante estilo Windows App (topo)
          Positioned(
            top: 10,
            left: 0,
            right: 0,
            child: Center(
              child: _toolbarVisible ? _buildFloatingToolbar() : _buildCollapsedHandle(),
            ),
          ),

          // Barra de teclas especiais (parte inferior)
          if (_specialKeysVisible)
            Positioned(
              left: 12,
              right: 12,
              bottom: 12,
              child: _buildSpecialKeysBar(),
            ),
        ],
      ),
    );
  }

  Widget _buildVirtualCursor(BoxConstraints constraints) {
    final viewW = constraints.maxWidth;
    final viewH = constraints.maxHeight;
    final remoteAspect = _remoteW / _remoteH;
    final viewAspect = viewW / viewH;

    double drawW, drawH, offsetX, offsetY;
    if (viewAspect > remoteAspect) {
      drawH = viewH;
      drawW = drawH * remoteAspect;
      offsetX = (viewW - drawW) / 2;
      offsetY = 0;
    } else {
      drawW = viewW;
      drawH = drawW / remoteAspect;
      offsetX = 0;
      offsetY = (viewH - drawH) / 2;
    }

    final left = offsetX + (_cursorX / _remoteW) * drawW;
    final top = offsetY + (_cursorY / _remoteH) * drawH;

    return Positioned(
      left: left - 6,
      top: top - 6,
      child: IgnorePointer(
        child: Container(
          width: 14,
          height: 14,
          decoration: BoxDecoration(
            color: const Color(0xFF38BDF8).withValues(alpha: 0.85),
            shape: BoxShape.circle,
            border: Border.all(color: Colors.white, width: 2),
          ),
        ),
      ),
    );
  }

  Widget _buildCollapsedHandle() {
    return GestureDetector(
      onTap: () => setState(() => _toolbarVisible = true),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 6),
        decoration: BoxDecoration(
          color: const Color(0xCC141923),
          borderRadius: BorderRadius.circular(20),
          border: Border.all(color: Colors.white24),
        ),
        child: const Icon(Icons.keyboard_arrow_down, color: Colors.white70, size: 20),
      ),
    );
  }

  Widget _buildFloatingToolbar() {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
      decoration: BoxDecoration(
        color: const Color(0xE6141923),
        borderRadius: BorderRadius.circular(28),
        border: Border.all(color: Colors.white12),
      ),
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            IconButton(
              tooltip: 'Ocultar barra',
              icon: const Icon(Icons.keyboard_arrow_up, color: Colors.white70, size: 20),
              onPressed: () => setState(() => _toolbarVisible = false),
            ),
            IconButton(
              tooltip: _inputMode == InputMode.trackpad ? 'Modo Trackpad' : 'Modo Toque Direto',
              icon: Icon(
                _inputMode == InputMode.trackpad ? Icons.mouse : Icons.touch_app,
                color: const Color(0xFF38BDF8),
                size: 20,
              ),
              onPressed: () {
                setState(() {
                  _inputMode = _inputMode == InputMode.trackpad
                      ? InputMode.directTouch
                      : InputMode.trackpad;
                });
              },
            ),
            IconButton(
              tooltip: 'Clique Direito',
              icon: const Icon(Icons.ads_click, color: Colors.white70, size: 20),
              onPressed: _rightClick,
            ),
            IconButton(
              tooltip: 'Teclado',
              icon: const Icon(Icons.keyboard, color: Colors.white70, size: 20),
              onPressed: () {
                _kbdFocus.requestFocus();
                SystemChannels.textInput.invokeMethod('TextInput.show');
              },
            ),
            IconButton(
              tooltip: 'Teclas Especiais',
              icon: Icon(
                Icons.tune,
                color: _specialKeysVisible ? const Color(0xFF38BDF8) : Colors.white70,
                size: 20,
              ),
              onPressed: () => setState(() => _specialKeysVisible = !_specialKeysVisible),
            ),
            PopupMenuButton<int>(
              tooltip: 'Qualidade',
              icon: const Icon(Icons.hd_outlined, color: Colors.white70, size: 20),
              color: const Color(0xFF1E2636),
              onSelected: (q) => setState(() => _quality = q),
              itemBuilder: (_) => [
                CheckedPopupMenuItem(value: 35, checked: _quality == 35, child: const Text('Rápido (35%)')),
                CheckedPopupMenuItem(value: 55, checked: _quality == 55, child: const Text('Balanceado (55%)')),
                CheckedPopupMenuItem(value: 80, checked: _quality == 80, child: const Text('Alta (80%)')),
              ],
            ),
            IconButton(
              tooltip: 'Resetar Zoom',
              icon: const Icon(Icons.fit_screen, color: Colors.white70, size: 20),
              onPressed: () => _transformCtrl.value = Matrix4.identity(),
            ),
            IconButton(
              tooltip: 'Desconectar',
              icon: const Icon(Icons.close, color: Color(0xFFEF4444), size: 20),
              onPressed: () => Navigator.pop(context),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildSpecialKeysBar() {
    Widget keyChip(String label, VoidCallback onTap, {bool active = false}) {
      return Padding(
        padding: const EdgeInsets.only(right: 6),
        child: ActionChip(
          label: Text(label, style: const TextStyle(fontSize: 12, color: Colors.white)),
          backgroundColor: active ? const Color(0xFF0284C7) : const Color(0xFF1E293B),
          side: BorderSide(color: active ? const Color(0xFF38BDF8) : Colors.white12),
          onPressed: onTap,
        ),
      );
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
      decoration: BoxDecoration(
        color: const Color(0xE6141923),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: Colors.white12),
      ),
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(
          children: [
            keyChip('Ctrl', () => _toggleModifier('ctrl', 0x11), active: _ctrlHeld),
            keyChip('Alt', () => _toggleModifier('alt', 0x12), active: _altHeld),
            keyChip('Shift', () => _toggleModifier('shift', 0x10), active: _shiftHeld),
            keyChip('Win', () => _client.tapKey(0x5B)),
            keyChip('Esc', () => _client.tapKey(0x1B)),
            keyChip('Tab', () => _client.tapKey(0x09)),
            keyChip('Enter', () => _client.tapKey(0x0D)),
            keyChip('Del', () => _client.tapKey(0x2E)),
            keyChip('Scroll ↑', () => _scroll(240)),
            keyChip('Scroll ↓', () => _scroll(-240)),
          ],
        ),
      ),
    );
  }
}
