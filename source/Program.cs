using System;
using QrCodeGenerator.UI;
using WUH.Shared;

namespace QrCodeGenerator
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args) => UtilityForm.RunApp("QR Code Generator", () => new MainForm());
    }
}
