using System;

namespace QrCodeGenerator.Core
{
    /// <summary>Reed-Solomon error correction over GF(256) with the QR polynomial x^8+x^4+x^3+x^2+1 (0x11D).</summary>
    public static class ReedSolomon
    {
        private static readonly byte[] Exp = new byte[512];
        private static readonly int[] Log = new int[256];

        static ReedSolomon()
        {
            var x = 1;
            for (var i = 0; i < 255; i++)
            {
                Exp[i] = (byte)x;
                Log[x] = i;
                x <<= 1;
                if (x >= 256) x ^= 0x11D;
            }
            for (var i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
        }

        public static byte Multiply(byte a, byte b) => a == 0 || b == 0 ? (byte)0 : Exp[Log[a] + Log[b]];

        /// <summary>The generator polynomial's coefficients below the leading x^degree term, highest power first.</summary>
        public static byte[] Divisor(int degree)
        {
            if (degree < 1 || degree > 255) throw new ArgumentOutOfRangeException(nameof(degree));
            var result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;
            for (var i = 0; i < degree; i++)
            {
                for (var j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 2);
            }
            return result;
        }

        /// <summary>The powers of alpha for each coefficient of the generator, leading coefficient first (it is alpha^0).</summary>
        public static int[] GeneratorExponents(int degree)
        {
            var d = Divisor(degree);
            var e = new int[degree + 1];
            e[0] = 0;
            for (var i = 0; i < degree; i++) e[i + 1] = Log[d[i]];
            return e;
        }

        /// <summary>The error-correction bytes for a block of data.</summary>
        public static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (var b in data)
            {
                var factor = (byte)(b ^ result[0]);
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (var i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }
    }
}
