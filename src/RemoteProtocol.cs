using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace OtimizadorWindows
{
    public enum RemoteMsgType : byte
    {
        Auth = 1,
        AuthOk = 2,
        AuthFail = 3,
        Ping = 4,
        Pong = 5,
        RequestFrame = 10,
        FrameData = 11,
        MouseEvent = 12,
        KeyEvent = 13,
        SendText = 14,
        RequestXray = 20,
        XrayData = 21,
        RequestTemp = 22,
        TempData = 23,
        RequestCleanTemp = 24,
        CommandResult = 25,
        RequestReboot = 26
    }

    public static class RemoteProtocol
    {
        public const int DefaultPort = 54890;

        public static string GenerateSecureToken(int length = 16)
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
            byte[] data = new byte[length];
            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
            {
                rng.GetBytes(data);
            }
            var sb = new StringBuilder(length);
            for (int i = 0; i < length; i++)
                sb.Append(chars[data[i] % chars.Length]);
            return sb.ToString();
        }

        public static void SendMessage(NetworkStream stream, RemoteMsgType type, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            int totalLen = 1 + payload.Length;
            byte[] header = new byte[5];
            header[0] = (byte)(totalLen & 0xFF);
            header[1] = (byte)((totalLen >> 8) & 0xFF);
            header[2] = (byte)((totalLen >> 16) & 0xFF);
            header[3] = (byte)((totalLen >> 24) & 0xFF);
            header[4] = (byte)type;

            stream.Write(header, 0, 5);
            if (payload.Length > 0)
                stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        public static void SendText(NetworkStream stream, RemoteMsgType type, string text)
        {
            SendMessage(stream, type, Encoding.UTF8.GetBytes(text ?? ""));
        }

        public static bool ReadMessage(NetworkStream stream, out RemoteMsgType type, out byte[] payload)
        {
            type = 0;
            payload = null;
            byte[] lenBuf = ReadExact(stream, 4);
            if (lenBuf == null) return false;

            int totalLen = lenBuf[0] | (lenBuf[1] << 8) | (lenBuf[2] << 16) | (lenBuf[3] << 24);
            if (totalLen < 1 || totalLen > 20 * 1024 * 1024) return false;

            byte[] body = ReadExact(stream, totalLen);
            if (body == null) return false;

            type = (RemoteMsgType)body[0];
            payload = new byte[totalLen - 1];
            if (payload.Length > 0)
                Buffer.BlockCopy(body, 1, payload, 0, payload.Length);
            return true;
        }

        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buf = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buf, offset, count - offset);
                if (read <= 0) return null;
                offset += read;
            }
            return buf;
        }
    }

    public static class RemoteConfig
    {
        private static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "remote_config.ini"); }
        }

        public static void Load(out int port, out string token)
        {
            port = RemoteProtocol.DefaultPort;
            token = "";
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    token = RemoteProtocol.GenerateSecureToken(16);
                    Save(port, token);
                    return;
                }
                foreach (string line in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    if (k.Equals("Port", StringComparison.OrdinalIgnoreCase))
                    {
                        int p;
                        if (int.TryParse(v, out p) && p > 0 && p < 65536) port = p;
                    }
                    else if (k.Equals("Token", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(v))
                    {
                        token = v;
                    }
                }
                if (string.IsNullOrEmpty(token))
                {
                    token = RemoteProtocol.GenerateSecureToken(16);
                    Save(port, token);
                }
            }
            catch
            {
                if (string.IsNullOrEmpty(token)) token = RemoteProtocol.GenerateSecureToken(16);
            }
        }

        public static void Save(int port, string token)
        {
            try
            {
                string safeToken = string.IsNullOrEmpty(token) ? RemoteProtocol.GenerateSecureToken(16) : token;
                string content = string.Format("Port={0}\r\nToken={1}\r\n", port, safeToken);
                File.WriteAllText(ConfigPath, content, Encoding.UTF8);
            }
            catch { }
        }
    }
}
