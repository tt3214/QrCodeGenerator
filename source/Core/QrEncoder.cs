using System;
using System.Collections.Generic;
using System.Text;

namespace QrCodeGenerator.Core
{
    public enum QrEcc { Low = 0, Medium = 1, Quartile = 2, High = 3 }

    public enum QrMode { Numeric, Alphanumeric, Byte }

    /// <summary>Raised when the text does not fit in a version 40 symbol at the chosen error-correction level.</summary>
    public sealed class QrTooLongException : Exception
    {
        public QrTooLongException() : base("That is more than a QR code can hold at this error-correction level.") { }
    }

    /// <summary>A finished QR symbol. Modules are addressed [x, y], true = dark.</summary>
    public sealed class QrCode
    {
        private readonly bool[,] _modules;

        internal QrCode(int version, QrEcc ecc, QrMode mode, int mask, bool[,] modules, byte[] codewords)
        {
            Version = version; Ecc = ecc; Mode = mode; Mask = mask; _modules = modules; Codewords = codewords;
            Size = version * 4 + 17;
        }

        public int Version { get; }
        public int Size { get; }
        public QrEcc Ecc { get; }
        public QrMode Mode { get; }
        public int Mask { get; }
        /// <summary>Data then error-correction codewords, interleaved exactly as they are placed in the symbol.</summary>
        public byte[] Codewords { get; }
        public bool this[int x, int y] => _modules[y, x];
    }

    /// <summary>QR Code Model 2 encoder (ISO/IEC 18004): numeric, alphanumeric and byte (UTF-8) modes, versions 1-40, levels L/M/Q/H.</summary>
    public static class QrEncoder
    {
        public const string AlphanumericChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

        // Error-correction codewords per block, and number of blocks, by [level L,M,Q,H][version]. Index 0 is unused.
        private static readonly int[][] EccPerBlock =
        {
            new[] { -1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            new[] { -1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { -1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
        };

        private static readonly int[][] BlockCount =
        {
            new[] { -1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            new[] { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            new[] { -1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            new[] { -1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 },
        };

        private static readonly int[] FormatBits = { 1, 0, 3, 2 }; // L, M, Q, H

        public static QrMode DetectMode(string text)
        {
            var numeric = true; var alnum = true;
            foreach (var c in text)
            {
                if (c < '0' || c > '9') numeric = false;
                if (AlphanumericChars.IndexOf(c) < 0) alnum = false;
            }
            return numeric ? QrMode.Numeric : alnum ? QrMode.Alphanumeric : QrMode.Byte;
        }

        public static int Size(int version) => version * 4 + 17;

        /// <summary>Modules that can hold codewords (everything except function patterns), before dividing into bytes.</summary>
        public static int RawDataModules(int version)
        {
            var result = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                var numAlign = version / 7 + 2;
                result -= (25 * numAlign - 10) * numAlign - 55;
                if (version >= 7) result -= 36;
            }
            return result;
        }

        public static int DataCodewords(int version, QrEcc ecc) =>
            RawDataModules(version) / 8 - EccPerBlock[(int)ecc][version] * BlockCount[(int)ecc][version];

        public static int EccCodewordsPerBlock(int version, QrEcc ecc) => EccPerBlock[(int)ecc][version];
        public static int NumBlocks(int version, QrEcc ecc) => BlockCount[(int)ecc][version];

        public static int[] AlignmentPositions(int version)
        {
            if (version == 1) return new int[0];
            var numAlign = version / 7 + 2;
            var step = version == 32 ? 26 : (version * 4 + numAlign * 2 + 1) / (numAlign * 2 - 2) * 2;
            var result = new int[numAlign];
            result[0] = 6;
            for (int i = numAlign - 1, pos = Size(version) - 7; i >= 1; i--, pos -= step) result[i] = pos;
            return result;
        }

        /// <summary>The 15 format bits (after masking with 0x5412) for a level and mask.</summary>
        public static int FormatInfo(QrEcc ecc, int mask)
        {
            var data = FormatBits[(int)ecc] << 3 | mask;
            var rem = data;
            for (var i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            return (data << 10 | rem) ^ 0x5412;
        }

        /// <summary>The 18 version information bits (versions 7 to 40).</summary>
        public static int VersionInfo(int version)
        {
            var rem = version;
            for (var i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            return version << 12 | rem;
        }

        /// <summary>Encodes text. A mask of -1 picks the one with the lowest penalty.</summary>
        public static QrCode Encode(string text, QrEcc ecc, int minVersion = 1, int mask = -1)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (minVersion < 1 || minVersion > 40) throw new ArgumentOutOfRangeException(nameof(minVersion));
            if (mask < -1 || mask > 7) throw new ArgumentOutOfRangeException(nameof(mask));

            var mode = DetectMode(text);
            byte[] bytes = mode == QrMode.Byte ? new UTF8Encoding(false).GetBytes(text) : null;
            var count = mode == QrMode.Byte ? bytes.Length : text.Length;

            int version, capacityBits = 0;
            for (version = minVersion; ; version++)
            {
                if (version > 40) throw new QrTooLongException();
                capacityBits = DataCodewords(version, ecc) * 8;
                var used = 4 + CountBits(mode, version) + DataBits(mode, count);
                if (count < (1 << CountBits(mode, version)) && used <= capacityBits) break;
            }

            var bits = new List<bool>();
            switch (mode)
            {
                case QrMode.Numeric:
                    Append(bits, 1, 4); Append(bits, count, CountBits(mode, version));
                    for (var i = 0; i < count; i += 3)
                    {
                        var n = Math.Min(3, count - i);
                        Append(bits, int.Parse(text.Substring(i, n)), n * 3 + 1);
                    }
                    break;
                case QrMode.Alphanumeric:
                    Append(bits, 2, 4); Append(bits, count, CountBits(mode, version));
                    for (var i = 0; i < count; i += 2)
                    {
                        if (i + 1 < count) Append(bits, AlphanumericChars.IndexOf(text[i]) * 45 + AlphanumericChars.IndexOf(text[i + 1]), 11);
                        else Append(bits, AlphanumericChars.IndexOf(text[i]), 6);
                    }
                    break;
                default:
                    Append(bits, 4, 4); Append(bits, count, CountBits(mode, version));
                    foreach (var b in bytes) Append(bits, b, 8);
                    break;
            }

            Append(bits, 0, Math.Min(4, capacityBits - bits.Count));
            Append(bits, 0, (8 - bits.Count % 8) % 8);
            for (var pad = 0xEC; bits.Count < capacityBits; pad ^= 0xEC ^ 0x11) Append(bits, pad, 8);

            var data = new byte[bits.Count / 8];
            for (var i = 0; i < bits.Count; i++) if (bits[i]) data[i >> 3] |= (byte)(0x80 >> (i & 7));

            return Build(version, ecc, mode, data, mask);
        }

        /// <summary>Builds a symbol from complete data codewords (used by tests with published vectors).</summary>
        public static QrCode Build(int version, QrEcc ecc, QrMode mode, byte[] data, int mask = -1)
        {
            if (data.Length != DataCodewords(version, ecc)) throw new ArgumentException("wrong number of data codewords");
            var codewords = AddEccAndInterleave(data, version, ecc);
            var size = Size(version);
            var modules = new bool[size, size];
            var isFunction = new bool[size, size];
            DrawFunctionPatterns(modules, isFunction, version, ecc);
            DrawCodewords(modules, isFunction, codewords, size);

            if (mask == -1)
            {
                var best = int.MaxValue;
                for (var m = 0; m < 8; m++)
                {
                    ApplyMask(modules, isFunction, size, m);
                    DrawFormat(modules, size, ecc, m);
                    var p = Penalty(modules, size);
                    if (p < best) { best = p; mask = m; }
                    ApplyMask(modules, isFunction, size, m); // undo
                }
            }
            ApplyMask(modules, isFunction, size, mask);
            DrawFormat(modules, size, ecc, mask);
            return new QrCode(version, ecc, mode, mask, modules, codewords);
        }

        private static int CountBits(QrMode mode, int version)
        {
            var band = version <= 9 ? 0 : version <= 26 ? 1 : 2;
            switch (mode)
            {
                case QrMode.Numeric: return new[] { 10, 12, 14 }[band];
                case QrMode.Alphanumeric: return new[] { 9, 11, 13 }[band];
                default: return new[] { 8, 16, 16 }[band];
            }
        }

        private static int DataBits(QrMode mode, int count)
        {
            switch (mode)
            {
                case QrMode.Numeric: return count / 3 * 10 + (count % 3 == 0 ? 0 : count % 3 == 1 ? 4 : 7);
                case QrMode.Alphanumeric: return count / 2 * 11 + count % 2 * 6;
                default: return count * 8;
            }
        }

        private static void Append(List<bool> bits, int value, int length)
        {
            for (var i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        private static byte[] AddEccAndInterleave(byte[] data, int version, QrEcc ecc)
        {
            var numBlocks = BlockCount[(int)ecc][version];
            var blockEccLen = EccPerBlock[(int)ecc][version];
            var rawCodewords = RawDataModules(version) / 8;
            var numShortBlocks = numBlocks - rawCodewords % numBlocks;
            var shortBlockLen = rawCodewords / numBlocks;

            var blocks = new byte[numBlocks][];
            var divisor = ReedSolomon.Divisor(blockEccLen);
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                var len = shortBlockLen - blockEccLen + (i < numShortBlocks ? 0 : 1);
                var dat = new byte[len];
                Array.Copy(data, k, dat, 0, len);
                k += len;
                var ecb = ReedSolomon.Remainder(dat, divisor);
                var block = new byte[len + blockEccLen];
                Array.Copy(dat, block, len);
                Array.Copy(ecb, 0, block, len, blockEccLen);
                blocks[i] = block;
            }

            var result = new byte[rawCodewords];
            var r = 0;
            var longDataLen = shortBlockLen - blockEccLen + 1;
            for (var i = 0; i < longDataLen; i++)
                for (var j = 0; j < numBlocks; j++)
                    if (i < blocks[j].Length - blockEccLen) result[r++] = blocks[j][i];
            for (var i = 0; i < blockEccLen; i++)
                for (var j = 0; j < numBlocks; j++)
                    result[r++] = blocks[j][blocks[j].Length - blockEccLen + i];
            if (r != rawCodewords) throw new InvalidOperationException("interleave length");
            return result;
        }

        private static void DrawFunctionPatterns(bool[,] m, bool[,] f, int version, QrEcc ecc)
        {
            var size = Size(version);
            for (var i = 0; i < size; i++)
            {
                Set(m, f, 6, i, i % 2 == 0);
                Set(m, f, i, 6, i % 2 == 0);
            }
            DrawFinder(m, f, 3, 3, size);
            DrawFinder(m, f, size - 4, 3, size);
            DrawFinder(m, f, 3, size - 4, size);

            var pos = AlignmentPositions(version);
            for (var a = 0; a < pos.Length; a++)
                for (var b = 0; b < pos.Length; b++)
                {
                    if ((a == 0 && b == 0) || (a == 0 && b == pos.Length - 1) || (a == pos.Length - 1 && b == 0)) continue;
                    for (var dy = -2; dy <= 2; dy++)
                        for (var dx = -2; dx <= 2; dx++)
                            Set(m, f, pos[a] + dx, pos[b] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }

            DrawFormat(m, size, ecc, 0); // reserves the area; redrawn after masking
            MarkFormatAndVersion(m, f, size, version);
        }

        private static void MarkFormatAndVersion(bool[,] m, bool[,] f, int size, int version)
        {
            for (var i = 0; i < 9; i++) { f[i, 8] = true; f[8, i] = true; }
            for (var i = 0; i < 8; i++) { f[8, size - 1 - i] = true; f[size - 1 - i, 8] = true; }
            m[size - 8, 8] = true; f[size - 8, 8] = true; // the always-dark module
            if (version >= 7)
            {
                var bits = VersionInfo(version);
                for (var i = 0; i < 18; i++)
                {
                    var dark = ((bits >> i) & 1) != 0;
                    var a = size - 11 + i % 3; var b = i / 3;
                    Set(m, f, a, b, dark);
                    Set(m, f, b, a, dark);
                }
            }
        }

        private static void DrawFinder(bool[,] m, bool[,] f, int cx, int cy, int size)
        {
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                {
                    var x = cx + dx; var y = cy + dy;
                    if (x < 0 || x >= size || y < 0 || y >= size) continue;
                    var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Set(m, f, x, y, dist != 2 && dist != 4);
                }
        }

        private static void Set(bool[,] m, bool[,] f, int x, int y, bool dark)
        {
            m[y, x] = dark;
            f[y, x] = true;
        }

        private static void DrawFormat(bool[,] m, int size, QrEcc ecc, int mask)
        {
            var bits = FormatInfo(ecc, mask);
            bool Bit(int i) => ((bits >> i) & 1) != 0;
            for (var i = 0; i <= 5; i++) m[i, 8] = Bit(i);
            m[7, 8] = Bit(6);
            m[8, 8] = Bit(7);
            m[8, 7] = Bit(8);
            for (var i = 9; i < 15; i++) m[8, 14 - i] = Bit(i);
            for (var i = 0; i < 8; i++) m[8, size - 1 - i] = Bit(i);
            for (var i = 8; i < 15; i++) m[size - 15 + i, 8] = Bit(i);
            m[size - 8, 8] = true;
        }

        private static void DrawCodewords(bool[,] m, bool[,] f, byte[] data, int size)
        {
            var i = 0;
            for (var right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (var vert = 0; vert < size; vert++)
                    for (var j = 0; j < 2; j++)
                    {
                        var x = right - j;
                        var upward = ((right + 1) & 2) == 0;
                        var y = upward ? size - 1 - vert : vert;
                        if (!f[y, x] && i < data.Length * 8)
                        {
                            m[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                            i++;
                        }
                    }
            }
            if (i != data.Length * 8) throw new InvalidOperationException("codeword placement");
        }

        public static bool MaskBit(int mask, int x, int y)
        {
            switch (mask)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                case 7: return ((x + y) % 2 + x * y % 3) % 2 == 0;
                default: throw new ArgumentOutOfRangeException(nameof(mask));
            }
        }

        private static void ApplyMask(bool[,] m, bool[,] f, int size, int mask)
        {
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    if (!f[y, x] && MaskBit(mask, x, y)) m[y, x] = !m[y, x];
        }

        /// <summary>The four penalty rules of ISO/IEC 18004 section 7.8.3 (runs, 2x2 blocks, finder-like patterns, dark balance).</summary>
        public static int Penalty(bool[,] m, int size)
        {
            var p = 0;
            for (var dir = 0; dir < 2; dir++)
                for (var a = 0; a < size; a++)
                {
                    bool Get(int i) => i >= 0 && i < size && (dir == 0 ? m[a, i] : m[i, a]);
                    var run = 1;
                    for (var i = 1; i < size; i++)
                    {
                        if (Get(i) == Get(i - 1)) run++;
                        else { if (run >= 5) p += 3 + run - 5; run = 1; }
                    }
                    if (run >= 5) p += 3 + run - 5;
                }
            for (var y = 0; y < size - 1; y++)
                for (var x = 0; x < size - 1; x++)
                {
                    var c = m[y, x];
                    if (c == m[y, x + 1] && c == m[y + 1, x] && c == m[y + 1, x + 1]) p += 3;
                }
            p += 40 * FinderLikeCount(m, size);
            var dark = 0;
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) if (m[y, x]) dark++;
            var total = size * size;
            var k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            p += Math.Max(0, k) * 10;
            return p;
        }

        /// <summary>How many rows/columns windows hold 1011101 with four light modules before or after it (outside the symbol counts as light).</summary>
        public static int FinderLikeCount(bool[,] m, int size)
        {
            var count = 0;
            for (var dir = 0; dir < 2; dir++)
                for (var a = 0; a < size; a++)
                {
                    bool Get(int i) => i >= 0 && i < size && (dir == 0 ? m[a, i] : m[i, a]);
                    for (var s = -4; s <= size - 7; s++)
                    {
                        if (s + 10 <= size - 1 && s + 4 >= 0 && Match(Get, s, true)) count++;
                        if (s >= 0 && Match(Get, s, false)) count++;
                    }
                }
            return count;
        }

        private static bool Match(Func<int, bool> get, int s, bool lightFirst)
        {
            var core = new[] { true, false, true, true, true, false, true };
            var offset = lightFirst ? s + 4 : s;
            for (var i = 0; i < 7; i++) if (get(offset + i) != core[i]) return false;
            for (var i = 0; i < 4; i++)
            {
                if (lightFirst) { if (get(s + i)) return false; }
                else if (get(s + 7 + i)) return false;
            }
            return true;
        }
    }
}
