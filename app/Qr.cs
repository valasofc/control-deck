// A small QR code maker for the panel's address: up to 42 letters, error correction M, mask 0.
// Always the 29 x 29 size, so a mark of 5 x 5 may cover the middle: that costs at most 9 of the 13 repairable parts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public static class Qr {
  static int Mul(int a, int b) { int r = 0; for (; b > 0; b >>= 1) { if ((b & 1) != 0) r ^= a; a <<= 1; if (a > 255) a ^= 0x11D; } return r; }
  static int[] Check(int[] data, int n) { // Reed-Solomon
    var g = new[] { 1 }; int root = 1;
    for (int i = 0; i < n; i++) { var x = new int[g.Length + 1]; for (int j = 0; j < g.Length; j++) { x[j] ^= g[j]; x[j + 1] ^= Mul(g[j], root); } g = x; root = Mul(root, 2); }
    var r = data.Concat(new int[n]).ToArray();
    for (int i = 0; i < data.Length; i++) { int f = r[i]; if (f != 0) for (int j = 0; j < g.Length; j++) r[i + j] ^= Mul(g[j], f); }
    return r.Skip(data.Length).ToArray();
  }
  // Rows of dark (true) and light squares, or null when the text is too long.
  public static bool[][] Make(string text) {
    var bytes = Encoding.UTF8.GetBytes(text); int[] room = { 16, 28, 44 }, extra = { 10, 16, 26 }; int v = 2;
    while (v < 3 && bytes.Length + 2 > room[v]) v++;
    if (v == 3) return null;
    var bits = new List<int>(); Action<int, int> put = delegate(int x, int n) { for (int i = n - 1; i >= 0; i--) bits.Add(x >> i & 1); };
    put(4, 4); put(bytes.Length, 8); foreach (byte b in bytes) put(b, 8);
    put(0, Math.Min(4, room[v] * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(0);
    for (int i = 0; bits.Count < room[v] * 8; i++) put(i % 2 == 0 ? 0xEC : 0x11, 8);
    var data = Enumerable.Range(0, room[v]).Select(i => bits.Skip(i * 8).Take(8).Aggregate(0, (a, b) => a * 2 + b)).ToArray();
    foreach (int c in Check(data, extra[v])) put(c, 8);

    int size = 21 + 4 * v; var m = new int[size, size]; // 0 free, 1 light, 2 dark
    Action<int, int, bool> set = delegate(int r, int c, bool on) { if (r >= 0 && c >= 0 && r < size && c < size) m[r, c] = on ? 2 : 1; };
    foreach (var at in new[] { new[] { 0, 0 }, new[] { 0, size - 7 }, new[] { size - 7, 0 } })
      for (int r = -1; r <= 7; r++) for (int c = -1; c <= 7; c++) { int d = Math.Max(Math.Abs(r - 3), Math.Abs(c - 3)); set(at[0] + r, at[1] + c, d != 2 && d != 4); }
    if (v > 0) for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) set(size - 7 + r, size - 7 + c, Math.Max(Math.Abs(r), Math.Abs(c)) != 1);
    for (int i = 8; i < size - 8; i++) { set(i, 6, i % 2 == 0); set(6, i, i % 2 == 0); }
    const int format = 0x5412; // level M, mask 0
    for (int i = 0; i < 15; i++) {
      bool on = (format >> i & 1) == 1;
      set(i < 6 ? i : i < 8 ? i + 1 : size - 15 + i, 8, on); set(8, i < 8 ? size - 1 - i : i == 8 ? 7 : 14 - i, on);
    }
    set(size - 8, 8, true);
    int n2 = 0; bool up = true;
    for (int c = size - 1; c > 0; c -= 2) {
      if (c == 6) c--;
      for (int k = 0; k < size; k++) for (int w = 0; w < 2; w++) {
        int r = up ? size - 1 - k : k, x = c - w; if (m[r, x] != 0) continue;
        bool on = n2 < bits.Count && bits[n2] == 1; n2++; m[r, x] = on ^ (r + x) % 2 == 0 ? 2 : 1;
      }
      up = !up;
    }
    return Enumerable.Range(0, size).Select(r => Enumerable.Range(0, size).Select(c => m[r, c] == 2).ToArray()).ToArray();
  }
}
