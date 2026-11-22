using System;
using System.IO;
using System.Text;

namespace PmxEditorMcp.SignatureDump
{
    public static class Program
    {
        /// <summary>標準出力と標準エラーは、リダイレクトされていれば UTF-8 で書く。</summary>
        public static int Main(string[] args)
        {
            return CommandRunner.Run(
                args,
                Console.IsOutputRedirected ? Utf8(Console.OpenStandardOutput()) : Console.Out,
                Console.IsErrorRedirected ? Utf8(Console.OpenStandardError()) : Console.Error);
        }

        private static TextWriter Utf8(Stream stream)
        {
            return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        }
    }
}
