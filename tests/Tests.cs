using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using QrCodeGenerator.Core;

namespace QrCodeGenerator.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();
        private static readonly QrEcc[] AllEcc = { QrEcc.Low, QrEcc.Medium, QrEcc.Quartile, QrEcc.High };

        private static int Main()
        {
            // ── published vectors ──
            Run("Reed-Solomon generator polynomials match the standard (degrees 7, 10, 13, 17)", () =>
            {
                SameInts(ReedSolomon.GeneratorExponents(7), new[] { 0, 87, 229, 146, 149, 238, 102, 21 }, "deg 7");
                SameInts(ReedSolomon.GeneratorExponents(10), new[] { 0, 251, 67, 46, 61, 118, 70, 64, 94, 32, 45 }, "deg 10");
                SameInts(ReedSolomon.GeneratorExponents(13), new[] { 0, 74, 152, 176, 100, 86, 100, 106, 104, 130, 218, 206, 140, 78 }, "deg 13");
                SameInts(ReedSolomon.GeneratorExponents(17), new[] { 0, 43, 139, 206, 78, 43, 239, 123, 206, 214, 147, 24, 99, 150, 39, 243, 163, 136 }, "deg 17");
            });
            Run("GF(256): x^8 reduces to 0x1D, and multiplication has identity 1 and is commutative", () =>
            {
                Assert(ReedSolomon.Multiply(2, 128) == 0x1D, "2*128");
                for (var a = 0; a < 256; a++)
                {
                    Assert(ReedSolomon.Multiply((byte)a, 1) == a && ReedSolomon.Multiply(1, (byte)a) == a && ReedSolomon.Multiply((byte)a, 0) == 0, "identity " + a);
                    for (var b = 0; b < 256; b += 7) Assert(ReedSolomon.Multiply((byte)a, (byte)b) == ReedSolomon.Multiply((byte)b, (byte)a), "commutes");
                    for (var b = 0; b < 256; b += 11) Assert(ReedSolomon.Multiply((byte)a, (byte)b) == GfMul(a, b), "matches shift-and-add multiply");
                }
            });
            Run("Format information bit strings match the standard", () =>
            {
                Assert(Bin(QrEncoder.FormatInfo(QrEcc.Low, 0), 15) == "111011111000100", "L0");
                Assert(Bin(QrEncoder.FormatInfo(QrEcc.Medium, 0), 15) == "101010000010010", "M0");
                Assert(Bin(QrEncoder.FormatInfo(QrEcc.Quartile, 0), 15) == "011010101011111", "Q0");
                Assert(Bin(QrEncoder.FormatInfo(QrEcc.High, 0), 15) == "001011010001001", "H0");
            });
            Run("All 32 format codes differ in at least 7 bits (BCH distance 7)", () =>
            {
                var codes = new List<int>();
                foreach (var e in AllEcc) for (var m = 0; m < 8; m++) codes.Add(QrEncoder.FormatInfo(e, m));
                for (var i = 0; i < codes.Count; i++) for (var j = i + 1; j < codes.Count; j++) Assert(PopCount(codes[i] ^ codes[j]) >= 7, i + "/" + j);
            });
            Run("Version information bit strings match the standard (7, 8, 40)", () =>
            {
                Assert(Bin(QrEncoder.VersionInfo(7), 18) == "000111110010010100", "v7");
                Assert(Bin(QrEncoder.VersionInfo(8), 18) == "001000010110111100", "v8");
                Assert(Bin(QrEncoder.VersionInfo(40), 18) == "101000110001101001", "v40");
            });
            Run("Alignment pattern positions match the standard", () =>
            {
                SameInts(QrEncoder.AlignmentPositions(1), new int[0], "v1");
                SameInts(QrEncoder.AlignmentPositions(2), new[] { 6, 18 }, "v2");
                SameInts(QrEncoder.AlignmentPositions(7), new[] { 6, 22, 38 }, "v7");
                SameInts(QrEncoder.AlignmentPositions(14), new[] { 6, 26, 46, 66 }, "v14");
                SameInts(QrEncoder.AlignmentPositions(21), new[] { 6, 28, 50, 72, 94 }, "v21");
                SameInts(QrEncoder.AlignmentPositions(32), new[] { 6, 34, 60, 86, 112, 138 }, "v32");
                SameInts(QrEncoder.AlignmentPositions(40), new[] { 6, 30, 58, 86, 114, 142, 170 }, "v40");
            });
            Run("Total codewords per version match the standard", () =>
            {
                var expected = new Dictionary<int, int> { { 1, 26 }, { 2, 44 }, { 3, 70 }, { 4, 100 }, { 5, 134 }, { 6, 172 }, { 7, 196 }, { 10, 346 }, { 20, 1085 }, { 40, 3706 } };
                foreach (var kv in expected) Assert(QrEncoder.RawDataModules(kv.Key) / 8 == kv.Value, "v" + kv.Key + " got " + QrEncoder.RawDataModules(kv.Key) / 8);
            });
            Run("Data codewords per version and level match the standard table", () =>
            {
                var t = new Dictionary<int, int[]> // version: L, M, Q, H
                {
                    { 1, new[] { 19, 16, 13, 9 } }, { 2, new[] { 34, 28, 22, 16 } }, { 3, new[] { 55, 44, 34, 26 } }, { 4, new[] { 80, 64, 48, 36 } },
                    { 5, new[] { 108, 86, 62, 46 } }, { 6, new[] { 136, 108, 76, 60 } }, { 7, new[] { 156, 124, 88, 66 } }, { 8, new[] { 194, 154, 110, 86 } }, { 9, new[] { 232, 182, 132, 100 } }, { 15, new[] { 523, 415, 295, 223 } }, { 25, new[] { 1276, 1000, 718, 538 } }, { 10, new[] { 274, 216, 154, 122 } }, { 20, new[] { 861, 669, 485, 385 } },
                    { 30, new[] { 1735, 1373, 985, 745 } }, { 40, new[] { 2956, 2334, 1666, 1276 } },
                };
                foreach (var kv in t) for (var e = 0; e < 4; e++) Assert(QrEncoder.DataCodewords(kv.Key, AllEcc[e]) == kv.Value[e], "v" + kv.Key + " level " + e + " got " + QrEncoder.DataCodewords(kv.Key, AllEcc[e]));
            });
            Run("Every version and level: block layout is consistent and data grows with version", () =>
            {
                for (var v = 1; v <= 40; v++)
                    foreach (var e in AllEcc)
                    {
                        var raw = QrEncoder.RawDataModules(v) / 8;
                        var blocks = QrEncoder.NumBlocks(v, e);
                        var ecc = QrEncoder.EccCodewordsPerBlock(v, e);
                        Assert(QrEncoder.DataCodewords(v, e) > 0 && QrEncoder.DataCodewords(v, e) + blocks * ecc == raw, "v" + v);
                        Assert(raw / blocks - ecc > 0, "block data v" + v);
                        if (v > 1) Assert(QrEncoder.DataCodewords(v, e) > QrEncoder.DataCodewords(v - 1, e), "grows v" + v);
                    }
            });
            Run("HELLO WORLD at version 1-M gives the published codewords", () =>
            {
                var qr = QrEncoder.Encode("HELLO WORLD", QrEcc.Medium);
                Assert(qr.Version == 1 && qr.Mode == QrMode.Alphanumeric, "version/mode");
                var expected = new byte[] { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17, 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 };
                Assert(qr.Codewords.SequenceEqual(expected), string.Join(",", qr.Codewords));
            });
            Run("Numeric example 01234567 matches the standard's bit stream", () =>
            {
                // 0001 0000001000 0000001100 0101011001 1000011 -> 10 20 0C 56 61 80 then pad bytes
                var qr = QrEncoder.Encode("01234567", QrEcc.Medium);
                var expectedStart = new byte[] { 0x10, 0x20, 0x0C, 0x56, 0x61, 0x80, 0xEC, 0x11 };
                Assert(qr.Codewords.Take(8).SequenceEqual(expectedStart), string.Join(",", qr.Codewords.Take(8).Select(b => b.ToString("X2"))));
            });
            Run("Mode selection is automatic", () =>
            {
                Assert(QrEncoder.DetectMode("0123456789") == QrMode.Numeric, "numeric");
                Assert(QrEncoder.DetectMode("HELLO WORLD $%*+-./:") == QrMode.Alphanumeric, "alnum");
                Assert(QrEncoder.DetectMode("hello") == QrMode.Byte, "lowercase is byte");
                Assert(QrEncoder.DetectMode("https://example.com") == QrMode.Byte, "url is byte");
                Assert(QrEncoder.DetectMode("1234A") == QrMode.Alphanumeric, "mixed");
                Assert(QrEncoder.DetectMode("é") == QrMode.Byte, "non-ascii");
            });
            Run("Capacity limits match the standard at versions 40-L and 40-H", () =>
            {
                CanEncode(new string('1', 7089), QrEcc.Low); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('1', 7090), QrEcc.Low));
                CanEncode(new string('A', 4296), QrEcc.Low); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('A', 4297), QrEcc.Low));
                CanEncode(new string('a', 2953), QrEcc.Low); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('a', 2954), QrEcc.Low));
                CanEncode(new string('1', 3057), QrEcc.High); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('1', 3058), QrEcc.High));
                CanEncode(new string('A', 1852), QrEcc.High); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('A', 1853), QrEcc.High));
                CanEncode(new string('a', 1273), QrEcc.High); Throws<QrTooLongException>(() => QrEncoder.Encode(new string('a', 1274), QrEcc.High));
            });
            Run("Smallest version is chosen (byte capacities 17/14/11/7 at version 1)", () =>
            {
                var caps = new[] { 17, 14, 11, 7 };
                for (var e = 0; e < 4; e++)
                {
                    Assert(QrEncoder.Encode(new string('a', caps[e]), AllEcc[e]).Version == 1, "fits v1 level " + e);
                    Assert(QrEncoder.Encode(new string('a', caps[e] + 1), AllEcc[e]).Version == 2, "needs v2 level " + e);
                }
                Assert(QrEncoder.Encode("abc", QrEcc.Low, 5).Version == 5, "minimum version honoured");
            });
            Run("Multi-byte UTF-8 counts bytes, not characters", () =>
            {
                var qr = QrEncoder.Encode(new string('€', 6), QrEcc.Low); // 18 bytes
                Assert(qr.Version == 2, "18 bytes need v2 at L, got v" + qr.Version);
                RoundTrip(qr, new string('€', 6));
            });

            // ── structure ──
            Run("Function patterns are in place: finders, timing, dark module, separators", () =>
            {
                foreach (var v in new[] { 1, 2, 7, 15, 40 })
                {
                    var qr = QrEncoder.Encode("A", QrEcc.Medium, v);
                    var n = qr.Size;
                    foreach (var o in new[] { new[] { 0, 0 }, new[] { n - 7, 0 }, new[] { 0, n - 7 } })
                        for (var dy = 0; dy < 7; dy++)
                            for (var dx = 0; dx < 7; dx++)
                            {
                                var ring = Math.Max(Math.Abs(dx - 3), Math.Abs(dy - 3));
                                Assert(qr[o[0] + dx, o[1] + dy] == (ring != 2), "finder v" + v);
                            }
                    for (var i = 8; i < n - 8; i++) { Assert(qr[i, 6] == (i % 2 == 0), "timing row v" + v); Assert(qr[6, i] == (i % 2 == 0), "timing col v" + v); }
                    Assert(qr[8, n - 8], "dark module v" + v);
                    for (var i = 0; i < 8; i++) { Assert(!qr[7, i] && !qr[i, 7], "sep TL"); Assert(!qr[n - 8, i] && !qr[n - 1 - i, 7], "sep TR"); Assert(!qr[7, n - 1 - i] && !qr[i, n - 8], "sep BL"); }
                }
            });
            Run("Penalty rules score hand-made patterns correctly", () =>
            {
                // blank 21x21: runs of 21 on 42 lines = (3+16)*42 = 798; 400 blocks * 3 = 1200; balance: 0 dark -> k = 9 -> 90
                var m = new bool[21, 21];
                Assert(QrEncoder.Penalty(m, 21) == 798 + 1200 + 90, "blank " + QrEncoder.Penalty(m, 21));
                // checkerboard: no runs, no 2x2 blocks, 221 dark of 441 -> k = 0
                var c = new bool[21, 21];
                for (var y = 0; y < 21; y++) for (var x = 0; x < 21; x++) c[y, x] = (x + y) % 2 == 0;
                Assert(QrEncoder.Penalty(c, 21) == 0, "checker " + QrEncoder.Penalty(c, 21));
                // checkerboard with one 5-run: flip nothing else; make row 0 x=0..4 dark (run of 5) in a fresh checkerboard
                var r = (bool[,])c.Clone();
                for (var x = 0; x < 5; x++) r[0, x] = true; // originally dark at even x; now x=1,3 become dark -> run of 5 plus neighbours
                Assert(QrEncoder.Penalty(r, 21) >= 3, "run scored");
            });
            Run("Finder-like 1011101 with four light modules beside it is counted in rows and columns, and costs 40 each", () =>
            {
                var one = new bool[21, 21];
                for (var i = 0; i < 11; i++) one[10, 5 + i] = "00001011101"[i] == '1';
                Assert(QrEncoder.FinderLikeCount(one, 21) == 2, "light on both sides counts twice");
                one[10, 16] = true; // a dark module right after: only the light-before form is left
                Assert(QrEncoder.FinderLikeCount(one, 21) == 1, "light-first row");
                var two = new bool[21, 21];
                for (var i = 0; i < 11; i++) two[10, 5 + i] = "10111010000"[i] == '1';
                two[10, 4] = true; // a dark module right before: only the light-after form is left
                Assert(QrEncoder.FinderLikeCount(two, 21) == 1, "light-after row");
                var col = new bool[21, 21];
                for (var i = 0; i < 11; i++) col[5 + i, 10] = "00001011101"[i] == '1';
                col[16, 10] = true;
                Assert(QrEncoder.FinderLikeCount(col, 21) == 1, "column");
                var edge = new bool[21, 21];
                for (var i = 0; i < 7; i++) edge[3, i] = "1011101"[i] == '1'; // at the left edge: the quiet zone counts as light
                Assert(QrEncoder.FinderLikeCount(edge, 21) == 2, "edge: quiet zone before and light modules after");
                var broken = new bool[21, 21];
                for (var i = 0; i < 11; i++) broken[10, 5 + i] = "00001011011"[i] == '1';
                Assert(QrEncoder.FinderLikeCount(broken, 21) == 0, "1011011 is not the pattern");
                var crowded = new bool[21, 21];
                for (var i = 0; i < 11; i++) crowded[10, 5 + i] = "00101011101"[i] == '1'; crowded[10, 16] = true; // only two light modules before, and a dark one after
                Assert(QrEncoder.FinderLikeCount(crowded, 21) == 0, "needs four light modules");
            });
            Run("The chosen mask has the lowest penalty of the eight", () =>
            {
                foreach (var text in new[] { "HELLO WORLD", "https://example.com", "0123456789012345", "WIFI:T:WPA;S:Example-Guest;P:secret;H:false;;" })
                {
                    var best = QrEncoder.Encode(text, QrEcc.Medium);
                    var scores = new int[8];
                    for (var m = 0; m < 8; m++) scores[m] = QrEncoder.Penalty(ToMatrix(QrEncoder.Encode(text, QrEcc.Medium, 1, m)), best.Size);
                    Assert(scores[best.Mask] == scores.Min(), text + " mask " + best.Mask + " scores " + string.Join(",", scores));
                }
            });

            // ── round trip with an independent decoder ──
            Run("Round trip: every version 1-40 at every level (160 symbols), filled to capacity", () =>
            {
                var rng = new Random(12345);
                var count = 0;
                for (var v = 1; v <= 40; v++)
                    foreach (var e in AllEcc)
                    {
                        var len = Math.Max(1, QrEncoder.DataCodewords(v, e) - 1 - (v >= 10 ? 2 : 1)); // as many bytes as fit
                        var sb = new StringBuilder();
                        for (var i = 0; i < len; i++) sb.Append((char)('a' + rng.Next(26)));
                        var qr = QrEncoder.Encode(sb.ToString(), e, v, v % 8);
                        Assert(qr.Version == v && qr.Mask == v % 8, "version/mask kept");
                        RoundTrip(qr, sb.ToString());
                        count++;
                    }
                Assert(count == 160, "count");
            });
            Run("Round trip: numeric and alphanumeric texts of length 0-120 and large ones, all levels", () =>
            {
                var rng = new Random(777);
                for (var len = 0; len <= 120; len++)
                    foreach (var e in AllEcc)
                    {
                        var num = new string(Enumerable.Range(0, len).Select(i => (char)('0' + rng.Next(10))).ToArray());
                        var aln = new string(Enumerable.Range(0, len).Select(i => QrEncoder.AlphanumericChars[rng.Next(45)]).ToArray());
                        var q1 = QrEncoder.Encode(num, e); RoundTrip(q1, num); Assert(q1.Mode == QrMode.Numeric, "num mode");
                        RoundTrip(QrEncoder.Encode(aln, e), aln);
                    }
                foreach (var len in new[] { 500, 2000, 4296 })
                {
                    var s = new string(Enumerable.Range(0, len).Select(i => QrEncoder.AlphanumericChars[(i * 7) % 45]).ToArray());
                    RoundTrip(QrEncoder.Encode(s, QrEcc.Low), s);
                }
                RoundTrip(QrEncoder.Encode(new string('9', 7089), QrEcc.Low), new string('9', 7089));
            });
            Run("Round trip: URLs, Wi-Fi, vCard, Unicode, automatic mask, every level", () =>
            {
                var texts = new[]
                {
                    "https://example.com", "https://example.com/path?query=a%20b&x=1#frag",
                    Payloads.Wifi("Example-Guest", "p;a:s\\s\"w,d", WifiSecurity.Wpa, false),
                    Payloads.VCard("Alex", "Example", "+15550100", "alex@example.com", "Example; Inc", "https://example.com"),
                    "héllo wörld ✓ 你好 😀", "a", new string('z', 255), new string('z', 256),
                };
                foreach (var t in texts) foreach (var e in AllEcc) RoundTrip(QrEncoder.Encode(t, e), t);
            });
            Run("All 8 masks at all 4 levels: format information is read back correctly", () =>
            {
                for (var m = 0; m < 8; m++)
                    foreach (var e in AllEcc)
                    {
                        var qr = QrEncoder.Encode("Mask " + m, e, 1, m);
                        var d = Decode(qr);
                        Assert(d.Mask == m && d.Ecc == e, "format read back");
                    }
            });
            Run("The decoder notices damage: a flipped data module breaks the Reed-Solomon check", () =>
            {
                var qr = QrEncoder.Encode("https://example.com", QrEcc.Medium);
                var m = ToMatrix(qr);
                var n = qr.Size;
                m[n - 1, n - 1] = !m[n - 1, n - 1]; // a data module in the bottom-right corner
                Throws<Exception>(() => Decode(m, n, qr.Version));
            });

            // ── payloads ──
            Run("Wi-Fi payload and escaping", () =>
            {
                Assert(Payloads.Wifi("Example-Guest", "pass1234", WifiSecurity.Wpa, false) == "WIFI:T:WPA;S:Example-Guest;P:pass1234;H:false;;", "plain");
                Assert(Payloads.Wifi("Cafe", "x", WifiSecurity.Wep, true) == "WIFI:T:WEP;S:Cafe;P:x;H:true;;", "wep hidden");
                Assert(Payloads.Wifi("Open", "ignored", WifiSecurity.None, false) == "WIFI:T:nopass;S:Open;H:false;;", "open network has no P");
                Assert(Payloads.EscapeWifi("a\\b;c,d:e\"f") == "a\\\\b\\;c\\,d\\:e\\\"f", "all five escaped");
                Assert(Payloads.Wifi("My;Net:1", "p\"w\\d", WifiSecurity.Wpa, false) == "WIFI:T:WPA;S:My\\;Net\\:1;P:p\\\"w\\\\d;H:false;;", "in payload");
                Assert(Payloads.EscapeWifi("plain text 123") == "plain text 123", "untouched");
                Throws<ArgumentException>(() => Payloads.Wifi("", "x", WifiSecurity.Wpa, false));
                Throws<ArgumentException>(() => Payloads.Wifi("Net", "", WifiSecurity.Wpa, false));
            });
            Run("MECARD and vCard 3.0 payloads and escaping", () =>
            {
                Assert(Payloads.EscapeMecard("a;b:c,d\\e") == "a\\;b\\:c\\,d\\\\e", "mecard escape");
                Assert(Payloads.Mecard("Alex", "Example", "+15550100", "alex@example.com", "", "") == "MECARD:N:Example,Alex;TEL:+15550100;EMAIL:alex@example.com;;", "mecard");
                Assert(Payloads.Mecard("A,B", "O;Neil", "", "", "", "") == "MECARD:N:O\\;Neil,A\\,B;;", "mecard name escaping");
                Assert(Payloads.EscapeVCard("a;b,c\\d\ne") == "a\\;b\\,c\\\\d\\ne", "vcard escape");
                var v = Payloads.VCard("Alex", "Example", "+15550100", "alex@example.com", "Example, Inc", "https://example.com/a;b");
                Assert(v == "BEGIN:VCARD\r\nVERSION:3.0\r\nN:Example;Alex;;;\r\nFN:Alex Example\r\nORG:Example\\, Inc\r\nTEL:+15550100\r\nEMAIL:alex@example.com\r\nURL:https://example.com/a;b\r\nEND:VCARD", v);
                Throws<ArgumentException>(() => Payloads.VCard("", " ", "1", "", "", ""));
                Throws<ArgumentException>(() => Payloads.Mecard("", "", "1", "", "", ""));
            });
            Run("Email and phone payloads", () =>
            {
                Assert(Payloads.Email("a@example.com", "", "") == "mailto:a@example.com", "bare");
                Assert(Payloads.Email(" a@example.com ", "Hello & bye", "Line1\nLine2 é") == "mailto:a@example.com?subject=Hello%20%26%20bye&body=Line1%0D%0ALine2%20%C3%A9", "subject and body");
                Assert(Payloads.Email("a@example.com", "", "Hi") == "mailto:a@example.com?body=Hi", "body only");
                foreach (var bad in new[] { "", "nope", "a@", "@b.com", "a@b@c", "a b@c.com", "a@b.com,c@d.com" }) Throws<ArgumentException>(() => Payloads.Email(bad, "", ""));
                Assert(Payloads.PercentEncode("A-z_0.9~ /?") == "A-z_0.9~%20%2F%3F", "percent");
                Assert(Payloads.Phone("+1 (555) 010-0123") == "tel:+15550100123", "formatted");
                Assert(Payloads.Phone("020.7946.0000") == "tel:02079460000", "dots");
                Throws<ArgumentException>(() => Payloads.Phone("12"));
                Throws<ArgumentException>(() => Payloads.Phone("555-CALL-NOW"));
                Throws<ArgumentException>(() => Payloads.Phone("1+5550100"));
                Throws<ArgumentException>(() => Payloads.Text(""));
                Assert(Payloads.Text("https://example.com") == "https://example.com", "text kept as typed");
            });

            // ── rendering ──
            Run("PNG: exact pixel scale, quiet zone of 4 modules, only black and white", () =>
            {
                var qr = QrEncoder.Encode("https://example.com", QrEcc.Medium);
                foreach (var scale in new[] { 1, 3, 10 })
                    using (var bmp = QrRender.ToBitmap(qr, scale))
                    {
                        var across = qr.Size + 8;
                        Assert(bmp.Width == across * scale && bmp.Height == across * scale, "size");
                        var colours = new HashSet<int>();
                        for (var y = 0; y < bmp.Height; y++)
                            for (var x = 0; x < bmp.Width; x++)
                            {
                                var px = bmp.GetPixel(x, y);
                                colours.Add(px.ToArgb());
                                var mx = x / scale - 4; var my = y / scale - 4;
                                var dark = mx >= 0 && my >= 0 && mx < qr.Size && my < qr.Size && qr[mx, my];
                                Assert(px.ToArgb() == (dark ? Color.Black : Color.White).ToArgb(), "pixel " + x + "," + y);
                            }
                        Assert(colours.Count == 2, "only black and white");
                        for (var i = 0; i < 4 * scale; i++) Assert(bmp.GetPixel(i, bmp.Height / 2).ToArgb() == Color.White.ToArgb(), "quiet zone");
                    }
                Throws<ArgumentOutOfRangeException>(() => QrRender.ToBitmap(qr, 0));
                Throws<ArgumentOutOfRangeException>(() => QrRender.ToBitmap(qr, QrRender.MaxScale(qr) + 1));
            });
            Run("SVG: valid XML, viewBox with quiet zone, path reproduces every module", () =>
            {
                var qr = QrEncoder.Encode("HELLO WORLD", QrEcc.Quartile);
                var doc = XDocument.Parse(QrRender.ToSvg(qr, 5));
                var root = doc.Root;
                var across = qr.Size + 8;
                Assert(root.Attribute("viewBox").Value == "0 0 " + across + " " + across, "viewBox");
                Assert(root.Attribute("width").Value == (across * 5).ToString(), "width");
                var d = root.Elements().First(e => e.Name.LocalName == "path").Attribute("d").Value;
                var grid = new bool[qr.Size, qr.Size];
                foreach (var seg in d.Split(new[] { 'M' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = seg.Split('h'); var xy = parts[0].Split(' ');
                    var x0 = int.Parse(xy[0]) - 4; var y0 = int.Parse(xy[1]) - 4; var len = int.Parse(parts[1].Substring(0, parts[1].IndexOf('v')));
                    for (var i = 0; i < len; i++) grid[y0, x0 + i] = true;
                }
                for (var y = 0; y < qr.Size; y++) for (var x = 0; x < qr.Size; x++) Assert(grid[y, x] == qr[x, y], "module " + x + "," + y);
            });

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + Failures.Count + " failed");
            foreach (var f in Failures) Console.WriteLine("  FAILED: " + f);
            return Failures.Count == 0 ? 0 : 1;
        }

        // ───────── independent decoder (reads the finished matrix; shares only the block-count tables) ─────────

        private sealed class Decoded { public QrEcc Ecc; public int Mask; public string Text; }

        private static bool[,] ToMatrix(QrCode qr)
        {
            var m = new bool[qr.Size, qr.Size];
            for (var y = 0; y < qr.Size; y++) for (var x = 0; x < qr.Size; x++) m[y, x] = qr[x, y];
            return m;
        }

        private static void RoundTrip(QrCode qr, string expected)
        {
            var d = Decode(qr);
            Assert(d.Text == expected, "decoded text differs (v" + qr.Version + ", " + qr.Ecc + ")");
            Assert(d.Ecc == qr.Ecc && d.Mask == qr.Mask, "format info");
        }

        private static Decoded Decode(QrCode qr) => Decode(ToMatrix(qr), qr.Size, qr.Version);

        // m is [row, column]
        private static Decoded Decode(bool[,] m, int n, int version)
        {
            // 1. format information from both copies, most significant bit first (x, y)
            var first = new[] { new[] { 0, 8 }, new[] { 1, 8 }, new[] { 2, 8 }, new[] { 3, 8 }, new[] { 4, 8 }, new[] { 5, 8 }, new[] { 7, 8 }, new[] { 8, 8 },
                                new[] { 8, 7 }, new[] { 8, 5 }, new[] { 8, 4 }, new[] { 8, 3 }, new[] { 8, 2 }, new[] { 8, 1 }, new[] { 8, 0 } };
            var second = new List<int[]>();
            for (var y = n - 1; y >= n - 7; y--) second.Add(new[] { 8, y });
            for (var x = n - 8; x <= n - 1; x++) second.Add(new[] { x, 8 });
            int copy1 = 0, copy2 = 0;
            foreach (var p in first) copy1 = copy1 << 1 | (m[p[1], p[0]] ? 1 : 0);
            foreach (var p in second) copy2 = copy2 << 1 | (m[p[1], p[0]] ? 1 : 0);
            Assert(copy1 == copy2, "format copies differ: " + Bin(copy1, 15) + " vs " + Bin(copy2, 15));
            var found = -1;
            for (var e = 0; e < 4; e++) for (var mk = 0; mk < 8; mk++) if (BchFormat(e, mk) == (copy1 ^ 0x5412)) found = e * 8 + mk;
            Assert(found >= 0, "format information not valid");
            var ecc = AllEcc[found / 8]; var mask = found % 8;
            if (version >= 7)
            {
                // version information: both copies must agree with the version
                var v1 = 0; var v2 = 0;
                for (var i = 17; i >= 0; i--) { v1 = v1 << 1 | (m[i / 3, n - 11 + i % 3] ? 1 : 0); v2 = v2 << 1 | (m[n - 11 + i % 3, i / 3] ? 1 : 0); }
                Assert(v1 == v2 && (v1 >> 12) == version && v1 == QrEncoder.VersionInfo(version), "version information");
            }

            // 2. function-module map from the geometry in the standard
            var isFn = new bool[n, n];
            for (var r = 0; r < n; r++)
                for (var c = 0; c < n; c++)
                {
                    if ((r < 9 && c < 9) || (r < 9 && c >= n - 8) || (r >= n - 8 && c < 9)) isFn[r, c] = true;
                    if (r == 6 || c == 6) isFn[r, c] = true;
                    if (version >= 7 && ((r < 6 && c >= n - 11) || (c < 6 && r >= n - 11))) isFn[r, c] = true;
                }
            var centres = QrEncoder.AlignmentPositions(version);
            foreach (var cy in centres) foreach (var cx in centres)
                {
                    if ((cy == 6 && cx == 6) || (cy == 6 && cx == n - 7) || (cy == n - 7 && cx == 6)) continue;
                    for (var dr = -2; dr <= 2; dr++) for (var dc = -2; dc <= 2; dc++) isFn[cy + dr, cx + dc] = true;
                }

            // 3. read modules in the two-column zig-zag, unmasking as we go
            var bits = new List<bool>();
            var up = true;
            for (var col = n - 1; col > 0; col -= 2)
            {
                if (col == 6) col--;
                for (var k = 0; k < n; k++)
                {
                    var r = up ? n - 1 - k : k;
                    for (var d = 0; d < 2; d++)
                    {
                        var c = col - d;
                        if (isFn[r, c]) continue;
                        bits.Add(m[r, c] ^ MaskAt(mask, r, c));
                    }
                }
                up = !up;
            }
            var total = bits.Count / 8;
            Assert(total == QrEncoder.RawDataModules(version) / 8, "codeword count matches the version");
            Assert(bits.Skip(total * 8).All(b => !b), "remainder bits must be 0");
            var words = new byte[total];
            for (var i = 0; i < total * 8; i++) if (bits[i]) words[i / 8] |= (byte)(0x80 >> (i % 8));

            // 4. de-interleave
            var eccLen = QrEncoder.EccCodewordsPerBlock(version, ecc);
            var nb = QrEncoder.NumBlocks(version, ecc);
            var shortLen = total / nb;
            var nShort = nb - total % nb;
            var blocks = Enumerable.Range(0, nb).Select(b => new List<byte>()).ToArray();
            var pos = 0;
            for (var i = 0; i < shortLen - eccLen; i++) for (var b = 0; b < nb; b++) blocks[b].Add(words[pos++]);
            for (var b = nShort; b < nb; b++) blocks[b].Add(words[pos++]);
            var eccBlocks = Enumerable.Range(0, nb).Select(b => new List<byte>()).ToArray();
            for (var i = 0; i < eccLen; i++) for (var b = 0; b < nb; b++) eccBlocks[b].Add(words[pos++]);
            Assert(pos == total, "all codewords consumed");

            // 5. Reed-Solomon check: the received polynomial must vanish at alpha^0 .. alpha^(eccLen-1)
            var data = new List<byte>();
            for (var b = 0; b < nb; b++)
            {
                var all = blocks[b].Concat(eccBlocks[b]).ToList();
                var root = 1;
                for (var s = 0; s < eccLen; s++)
                {
                    var acc = 0;
                    foreach (var w in all) acc = GfMul(acc, root) ^ w;
                    Assert(acc == 0, "Reed-Solomon syndrome " + s + " of block " + b + " is not zero");
                    root = GfMul(root, 2);
                }
                data.AddRange(blocks[b]);
            }

            // 6. parse the data stream
            var stream = new List<bool>();
            foreach (var by in data) for (var i = 7; i >= 0; i--) stream.Add(((by >> i) & 1) != 0);
            var ptr = 0;
            Func<int, int> take = len => { var v = 0; for (var i = 0; i < len; i++) v = v << 1 | (stream[ptr++] ? 1 : 0); return v; };
            var text = new StringBuilder();
            var band = version <= 9 ? 0 : version <= 26 ? 1 : 2;
            while (stream.Count - ptr >= 4)
            {
                var mode = take(4);
                if (mode == 0) break;
                if (mode == 1)
                {
                    var cnt = take(new[] { 10, 12, 14 }[band]);
                    for (; cnt >= 3; cnt -= 3) text.Append(take(10).ToString("D3"));
                    if (cnt == 2) text.Append(take(7).ToString("D2"));
                    if (cnt == 1) text.Append(take(4).ToString("D1"));
                }
                else if (mode == 2)
                {
                    var cnt = take(new[] { 9, 11, 13 }[band]);
                    for (; cnt >= 2; cnt -= 2) { var v = take(11); text.Append(QrEncoder.AlphanumericChars[v / 45]).Append(QrEncoder.AlphanumericChars[v % 45]); }
                    if (cnt == 1) text.Append(QrEncoder.AlphanumericChars[take(6)]);
                }
                else if (mode == 4)
                {
                    var cnt = take(new[] { 8, 16, 16 }[band]);
                    var utf8 = new byte[cnt];
                    for (var i = 0; i < cnt; i++) utf8[i] = (byte)take(8);
                    text.Append(new UTF8Encoding(false, true).GetString(utf8));
                }
                else throw new Exception("unknown mode " + mode);
            }
            // everything after the terminator must be the 0xEC / 0x11 padding, byte aligned
            var padStart = (ptr + 7) / 8;
            for (var i = padStart; i < data.Count; i++) Assert(data[i] == ((i - padStart) % 2 == 0 ? 0xEC : 0x11), "pad bytes");
            return new Decoded { Ecc = ecc, Mask = mask, Text = text.ToString() };
        }

        private static bool MaskAt(int mask, int r, int c)
        {
            switch (mask)
            {
                case 0: return (r + c) % 2 == 0;
                case 1: return r % 2 == 0;
                case 2: return c % 3 == 0;
                case 3: return (r + c) % 3 == 0;
                case 4: return (r / 2 + c / 3) % 2 == 0;
                case 5: return (r * c) % 2 + (r * c) % 3 == 0;
                case 6: return ((r * c) % 2 + (r * c) % 3) % 2 == 0;
                default: return ((r + c) % 2 + (r * c) % 3) % 2 == 0;
            }
        }

        private static int BchFormat(int eccIndex, int mask)
        {
            var level = new[] { 1, 0, 3, 2 }[eccIndex];
            var data = level << 3 | mask;
            var v = data << 10;
            for (var bit = 14; bit >= 10; bit--) if (((v >> bit) & 1) != 0) v ^= 0x537 << (bit - 10);
            return data << 10 | (v & 0x3FF);
        }

        private static int GfMul(int a, int b)
        {
            var r = 0;
            while (b > 0) { if ((b & 1) != 0) r ^= a; a <<= 1; if ((a & 0x100) != 0) a ^= 0x11D; b >>= 1; }
            return r;
        }

        // ───────── helpers ─────────

        private static string Bin(int v, int bits) => Convert.ToString(v, 2).PadLeft(bits, '0');
        private static int PopCount(int v) { var c = 0; while (v != 0) { c += v & 1; v >>= 1; } return c; }
        private static void CanEncode(string t, QrEcc e) { var q = QrEncoder.Encode(t, e); Assert(q.Version >= 1, "encoded"); }

        private static void SameInts(int[] actual, int[] expected, string what) =>
            Assert(actual.SequenceEqual(expected), what + ": " + string.Join(",", actual) + " vs " + string.Join(",", expected));

        private static void Run(string name, Action test)
        {
            try { test(); _passed++; Console.WriteLine("  ok   " + name); }
            catch (Exception ex) { Failures.Add(name + ": " + ex.Message); Console.WriteLine("  FAIL " + name + ": " + ex.Message); }
        }

        private static void Assert(bool condition, string detail = "") { if (!condition) throw new Exception("assertion failed " + detail); }

        private static void Throws<T>(Action a) where T : Exception
        {
            try { a(); }
            catch (T) { return; }
            throw new Exception("expected " + typeof(T).Name);
        }
    }
}
