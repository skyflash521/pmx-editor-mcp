using System;
using System.IO;
using System.Text;

namespace PmxEditorMcp.SignatureDump
{
    public static class SkillSourceRunner
    {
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

            if (args.Length != 2)
            {
                error.WriteLine("引数は2つ: <スキルの置き場> <書き出し先パス>");
                return ExitCodes.InvalidArguments;
            }

            string built;
            try
            {
                built = SkillSourceBuilder.Build(args[0]);
            }
            catch (Exception exception)
            {
                error.WriteLine("スキルを読めない: " + args[0]);
                error.WriteLine(exception.Message);
                return ExitCodes.InputUnavailable;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1])));
                File.WriteAllText(args[1], built, new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                error.WriteLine("結果を書き出せない: " + args[1]);
                error.WriteLine(exception.Message);
                return ExitCodes.WriteFailed;
            }

            output.WriteLine("書き出した: " + args[1]);

            return ExitCodes.Success;
        }
    }
}
