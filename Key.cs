using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Ma ket noi: gom ten may, tai khoan, mat khau. Chi la ma hoa dang chu, KHONG phai mat ma: ai co ma la doc duoc.
class Key {
    public string Host, User, Pass;
    const string Prefix = "MAYIN1-", Abc = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public override string ToString() {
        byte[] body = Encoding.UTF8.GetBytes(Host + "\n" + User + "\n" + Pass);
        var all = new List<byte>(Sum(body));
        all.AddRange(body);
        var s = new StringBuilder(Prefix);
        int buf = 0, bits = 0;
        foreach (byte b in all) {
            buf = (buf << 8 | b) & 0xffff; bits += 8;
            while (bits >= 5) { bits -= 5; s.Append(Abc[buf >> bits & 31]); }
        }
        if (bits > 0) s.Append(Abc[buf << 5 - bits & 31]);
        return s.ToString();
    }

    // Tim ma trong doan chu bat ky (vi du ca tin nhan Zalo). null = khong co ma dung
    public static Key Find(string text) {
        foreach (Match m in Regex.Matches(text ?? "", @"MAYIN1-([A-Z2-7]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) {
            var o = new List<byte>();
            int buf = 0, bits = 0;
            foreach (char c in m.Groups[1].Value.ToUpperInvariant()) {
                buf = (buf << 5 | Abc.IndexOf(c)) & 0xffff; bits += 5;
                if (bits >= 8) { bits -= 8; o.Add((byte)(buf >> bits)); }
            }
            if (o.Count < 5) continue;
            byte[] body = o.GetRange(4, o.Count - 4).ToArray(), sum = Sum(body);
            if (sum[0] != o[0] || sum[1] != o[1] || sum[2] != o[2] || sum[3] != o[3]) continue;
            string[] p = Encoding.UTF8.GetString(body).Split(new[] { '\n' }, 3);
            if (p.Length == 3 && Regex.IsMatch(p[0], @"^[\w-]+$") && Regex.IsMatch(p[1], @"^[\w.-]+$") && p[2] != "")
                return new Key { Host = p[0], User = p[1], Pass = p[2] };
        }
        return null;
    }

    static byte[] Sum(byte[] b) {
        using (var h = SHA256.Create()) { var r = new byte[4]; Array.Copy(h.ComputeHash(b), r, 4); return r; }
    }

    public static string NewPassword() {
        const string abc = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var s = new StringBuilder();
        using (var g = RandomNumberGenerator.Create()) {
            var b = new byte[1];
            while (s.Length < 12) { g.GetBytes(b); if (b[0] < 224) s.Append(abc[b[0] % 56]); }
        }
        return s + "@Aa7";  // du loai ky tu cho chinh sach mat khau cua Windows
    }
}

// May chu nho mat khau (ma hoa bang DPAPI cua Windows) de lan sau mo len lay lai dung ma
static class Saved {
    static string PathName { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MayInWiFi", "maychu.bin"); } }
    public static string Load() {
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PathName), null, DataProtectionScope.CurrentUser)); }
        catch (Exception) { return null; }
    }
    public static void Store(string pass) {
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        File.WriteAllBytes(PathName, ProtectedData.Protect(Encoding.UTF8.GetBytes(pass), null, DataProtectionScope.CurrentUser));
    }
}
