using System.Globalization;
using System.Text;

namespace MremoteLP.Core.Logging;

public static class AppLog
{
    private static readonly object Gate = new();
    private static string? _directory;

    public static void Initialize(string directory, int retentionDays = 30)
    {
        lock (Gate)
        {
            _directory = directory;
            try
            {
                Directory.CreateDirectory(directory);
                var limit = DateTime.Now.AddDays(-retentionDays);
                foreach (var file in Directory.EnumerateFiles(directory, "app-*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit)
                    {
                        File.Delete(file);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message, Exception? ex = null) => Write("WARN", message, ex);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        lock (Gate)
        {
            if (_directory is null)
            {
                return;
            }

            try
            {
                var now = DateTime.Now;
                var path = Path.Combine(_directory, $"app-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
                var sb = new StringBuilder();
                sb.Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(' ').Append(level).Append(' ').AppendLine(message);
                if (ex is not null)
                {
                    sb.Append("  ").Append(ex.GetType().FullName).Append(": ").AppendLine(ex.Message);
                }

                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception)
            {
            }
        }
    }
}
