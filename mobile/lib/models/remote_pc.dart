class RemotePc {
  final String id;
  final String name;
  final String group;
  final String host;
  final int port;
  final String token;

  // Runtime status (not persisted)
  bool? isOnline;
  String? remoteInfo;

  RemotePc({
    required this.id,
    required this.name,
    this.group = 'Geral',
    required this.host,
    this.port = 54890,
    required this.token,
    this.isOnline,
    this.remoteInfo,
  });

  RemotePc copyWith({
    String? id,
    String? name,
    String? group,
    String? host,
    int? port,
    String? token,
    bool? isOnline,
    String? remoteInfo,
  }) {
    return RemotePc(
      id: id ?? this.id,
      name: name ?? this.name,
      group: group ?? this.group,
      host: host ?? this.host,
      port: port ?? this.port,
      token: token ?? this.token,
      isOnline: isOnline ?? this.isOnline,
      remoteInfo: remoteInfo ?? this.remoteInfo,
    );
  }

  Map<String, dynamic> toJson() => {
        'id': id,
        'name': name,
        'group': group,
        'host': host,
        'port': port,
        'token': token,
      };

  factory RemotePc.fromJson(Map<String, dynamic> json) => RemotePc(
        id: json['id'] as String? ?? DateTime.now().microsecondsSinceEpoch.toString(),
        name: json['name'] as String? ?? 'PC',
        group: (json['group'] as String?)?.trim().isNotEmpty == true ? (json['group'] as String).trim() : 'Geral',
        host: json['host'] as String? ?? '',
        port: (json['port'] as num?)?.toInt() ?? 54890,
        token: json['token'] as String? ?? '',
      );
}
