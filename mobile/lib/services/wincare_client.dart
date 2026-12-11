import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

class RemoteMsgType {
  static const int auth = 1;
  static const int authOk = 2;
  static const int authFail = 3;
  static const int ping = 4;
  static const int pong = 5;
  static const int requestFrame = 10;
  static const int frameData = 11;
  static const int mouseEvent = 12;
  static const int keyEvent = 13;
  static const int sendText = 14;
  static const int requestXray = 20;
  static const int xrayData = 21;
  static const int requestTemp = 22;
  static const int tempData = 23;
  static const int requestCleanTemp = 24;
  static const int commandResult = 25;
  static const int requestReboot = 26;
}

class RemoteMessage {
  final int type;
  final Uint8List payload;

  RemoteMessage(this.type, this.payload);

  String get text => utf8.decode(payload, allowMalformed: true);
}

class RemoteFrame {
  final int width;
  final int height;
  final Uint8List jpegBytes;

  RemoteFrame({
    required this.width,
    required this.height,
    required this.jpegBytes,
  });
}

/// Cliente TCP binário compatível com RemoteProtocol.cs / RemoteAgentServer.cs
class WinCareClient {
  Socket? _socket;
  final BytesBuilder _buffer = BytesBuilder(copy: false);
  final List<Completer<RemoteMessage>> _waiters = [];
  final List<RemoteMessage> _queue = [];
  bool _connected = false;
  String? machineName;

  bool get isConnected => _connected && _socket != null;

  Future<void> connect(
    String host,
    int port,
    String token, {
    Duration timeout = const Duration(seconds: 6),
  }) async {
    await disconnect();
    final sock = await Socket.connect(host, port, timeout: timeout);
    sock.setOption(SocketOption.tcpNoDelay, true);
    _socket = sock;
    _connected = true;

    sock.listen(
      _onData,
      onError: (_) => _handleDisconnect(),
      onDone: _handleDisconnect,
      cancelOnError: true,
    );

    sendText(RemoteMsgType.auth, token);
    final resp = await readMessage(timeout: timeout);
    if (resp.type != RemoteMsgType.authOk) {
      await disconnect();
      throw Exception(resp.text.isNotEmpty ? resp.text : 'Autenticação recusada');
    }
    machineName = resp.text;
  }

  void _onData(Uint8List chunk) {
    _buffer.add(chunk);
    _drainBuffer();
  }

  void _drainBuffer() {
    while (true) {
      final bytes = _buffer.toBytes();
      if (bytes.length < 4) return;

      final totalLen = bytes[0] |
          (bytes[1] << 8) |
          (bytes[2] << 16) |
          (bytes[3] << 24);

      if (totalLen < 1 || totalLen > 20 * 1024 * 1024) {
        _handleDisconnect();
        return;
      }

      if (bytes.length < 4 + totalLen) return;

      final type = bytes[4];
      final payload = Uint8List.fromList(bytes.sublist(5, 4 + totalLen));
      final remaining = bytes.sublist(4 + totalLen);

      _buffer.clear();
      if (remaining.isNotEmpty) {
        _buffer.add(remaining);
      }

      final msg = RemoteMessage(type, payload);
      if (_waiters.isNotEmpty) {
        final completer = _waiters.removeAt(0);
        if (!completer.isCompleted) {
          completer.complete(msg);
        }
      } else {
        _queue.add(msg);
      }
    }
  }

  void _handleDisconnect() {
    _connected = false;
    for (final w in _waiters) {
      if (!w.isCompleted) {
        w.completeError(Exception('Conexão encerrada'));
      }
    }
    _waiters.clear();
  }

  Future<RemoteMessage> readMessage({
    Duration timeout = const Duration(seconds: 15),
  }) {
    if (_queue.isNotEmpty) {
      return Future.value(_queue.removeAt(0));
    }
    if (!isConnected) {
      return Future.error(Exception('Desconectado'));
    }
    final completer = Completer<RemoteMessage>();
    _waiters.add(completer);
    return completer.future.timeout(timeout, onTimeout: () {
      _waiters.remove(completer);
      throw TimeoutException('Tempo esgotado aguardando resposta do agente');
    });
  }

  void sendMessage(int type, Uint8List payload) {
    final sock = _socket;
    if (sock == null || !_connected) return;
    final totalLen = 1 + payload.length;
    final header = Uint8List(5);
    header[0] = totalLen & 0xFF;
    header[1] = (totalLen >> 8) & 0xFF;
    header[2] = (totalLen >> 16) & 0xFF;
    header[3] = (totalLen >> 24) & 0xFF;
    header[4] = type & 0xFF;

    sock.add(header);
    if (payload.isNotEmpty) {
      sock.add(payload);
    }
  }

  void sendText(int type, String text) {
    sendMessage(type, Uint8List.fromList(utf8.encode(text)));
  }

  Future<String> ping() async {
    sendMessage(RemoteMsgType.ping, Uint8List(0));
    final msg = await readMessage(timeout: const Duration(seconds: 4));
    if (msg.type != RemoteMsgType.pong) {
      throw Exception('Resposta inesperada ao Ping');
    }
    return msg.text;
  }

  Future<RemoteFrame> requestFrame({int quality = 55}) async {
    final q = quality.clamp(20, 95);
    sendMessage(RemoteMsgType.requestFrame, Uint8List.fromList([q]));
    final msg = await readMessage(timeout: const Duration(seconds: 10));
    if (msg.type != RemoteMsgType.frameData || msg.payload.length < 8) {
      throw Exception('Frame inválido recebido');
    }
    final bd = ByteData.sublistView(msg.payload);
    final width = bd.getInt32(0, Endian.little);
    final height = bd.getInt32(4, Endian.little);
    final jpeg = Uint8List.sublistView(msg.payload, 8);
    return RemoteFrame(width: width, height: height, jpegBytes: jpeg);
  }

  /// action: 0=move, 1=ldown, 2=lup, 3=rdown, 4=rup, 5=mdown, 6=mup, 7=wheel
  void sendMouse(int action, int x, int y, {int delta = 0}) {
    final data = ByteData(13);
    data.setUint8(0, action);
    data.setInt32(1, x, Endian.little);
    data.setInt32(5, y, Endian.little);
    data.setInt32(9, delta, Endian.little);
    sendMessage(RemoteMsgType.mouseEvent, data.buffer.asUint8List());
  }

  void sendKey(int vk, bool isDown) {
    final data = Uint8List.fromList([isDown ? 1 : 0, vk & 0xFF, 0]);
    sendMessage(RemoteMsgType.keyEvent, data);
  }

  void tapKey(int vk) {
    sendKey(vk, true);
    sendKey(vk, false);
  }

  void sendUnicodeText(String text) {
    if (text.isEmpty) return;
    sendText(RemoteMsgType.sendText, text);
  }

  Future<String> requestXray() async {
    sendMessage(RemoteMsgType.requestXray, Uint8List(0));
    final msg = await readMessage(timeout: const Duration(seconds: 20));
    return msg.text;
  }

  Future<String> requestTemp() async {
    sendMessage(RemoteMsgType.requestTemp, Uint8List(0));
    final msg = await readMessage(timeout: const Duration(seconds: 15));
    return msg.text;
  }

  Future<String> requestCleanTemp() async {
    sendMessage(RemoteMsgType.requestCleanTemp, Uint8List(0));
    final msg = await readMessage(timeout: const Duration(seconds: 30));
    return msg.text;
  }

  Future<String> requestReboot() async {
    sendMessage(RemoteMsgType.requestReboot, Uint8List(0));
    final msg = await readMessage(timeout: const Duration(seconds: 10));
    return msg.text;
  }

  Future<void> disconnect() async {
    _connected = false;
    final sock = _socket;
    _socket = null;
    if (sock != null) {
      try {
        await sock.close();
      } catch (_) {}
      try {
        sock.destroy();
      } catch (_) {}
    }
    _buffer.clear();
    _queue.clear();
    _handleDisconnect();
  }

  /// Utilitário one-shot para checar status Online/Offline
  static Future<String?> quickPing(
    String host,
    int port,
    String token, {
    Duration timeout = const Duration(seconds: 3),
  }) async {
    final client = WinCareClient();
    try {
      await client.connect(host, port, token, timeout: timeout);
      return await client.ping();
    } catch (_) {
      return null;
    } finally {
      await client.disconnect();
    }
  }
}
