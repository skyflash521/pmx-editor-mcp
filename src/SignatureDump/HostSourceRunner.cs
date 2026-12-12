using System;
using System.IO;

namespace PmxEditorMcp.SignatureDump
{
    public static class HostSourceRunner
    {
        private const int ArgumentCount = 11;

        /// <summary>
        /// 中継・ツールの結び付き・画面の構造の本文を、この順に1つずつ書き出す。最初に失敗したものの
        /// 終了コードを返し、その後のものは書き出さない。
        /// </summary>
        public static int Run(string[] args, TextWriter output, TextWriter error)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (error == null)
            {
                throw new ArgumentNullException(nameof(error));
            }

            if (args.Length != ArgumentCount)
            {
                error.WriteLine(
                    "引数は11: <PMXエディタ導入ディレクトリ> <能力対応表の正本のパス> <能力台帳のパス>"
                        + " <型役割表の正本のパス> <共通契約割当の正本のパス> <スキーマ正本のパス>"
                        + " <共通契約の正本のパス> <画面の構造の台帳のパス>"
                        + " <中継の書き出し先パス> <結び付きの書き出し先パス> <画面の構造の書き出し先パス>");
                return ExitCodes.InvalidArguments;
            }

            string editor = args[0];
            string map = args[1];
            string ledger = args[2];
            string roles = args[3];
            string assignments = args[4];
            string schemas = args[5];
            string contract = args[6];
            string structure = args[7];
            int code = RelaySourceRunner.Run(new[] { editor, map, ledger, args[8] }, output, error);
            if (code != ExitCodes.Success)
            {
                return code;
            }

            code = ToolBindingRunner.Run(
                new[] { editor, ledger, roles, assignments, map, schemas, contract, args[9] },
                output,
                error);
            if (code != ExitCodes.Success)
            {
                return code;
            }

            return UiStructureSourceRunner.Run(new[] { structure, args[10] }, output, error);
        }
    }
}
