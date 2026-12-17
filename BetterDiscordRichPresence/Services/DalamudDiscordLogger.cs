using System;
using System.Globalization;
using DiscordRPC.Logging;

namespace BetterDiscordRichPresence.Services
{
    // Hands DiscordRPC's own log lines to the Dalamud log while Discord logging is switched on in
    // the Debug tab, and drops them otherwise. They come from the Discord IPC thread, which the
    // Dalamud log is fine with.
    internal sealed class DalamudDiscordLogger : ILogger
    {
        private readonly Configuration configuration;

        public DalamudDiscordLogger(Configuration configuration)
        {
            this.configuration = configuration;
        }

        // Trace logs every frame read from the pipe, which is more than anyone wants to read.
        public LogLevel Level { get; set; } = LogLevel.Info;

        public void Trace(string message, params object[] args)
            => Write(LogLevel.Trace, message, args);

        public void Info(string message, params object[] args)
            => Write(LogLevel.Info, message, args);

        public void Warning(string message, params object[] args)
            => Write(LogLevel.Warning, message, args);

        // DiscordRPC calls every pipe that is not there an error, even while it is still looking
        // through the others, so its errors are logged as warnings. The plugin's own errors stand out.
        public void Error(string message, params object[] args)
            => Write(LogLevel.Error, message, args);

        private void Write(LogLevel level, string message, object[] args)
        {
            if (!configuration.DiscordDebugLogging || level < Level)
                return;

            var text = Format(message, args);
            switch (level)
            {
                case LogLevel.Trace:
                    Plugin.Log.Verbose("[DiscordRPC] {Message}", text);
                    break;
                case LogLevel.Info:
                    Plugin.Log.Information("[DiscordRPC] {Message}", text);
                    break;
                default:
                    Plugin.Log.Warning("[DiscordRPC] {Message}", text);
                    break;
            }
        }

        // DiscordRPC writes its messages as string.Format templates
        private static string Format(string message, object[] args)
        {
            if (args == null || args.Length == 0)
                return message;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, message, args);
            }
            catch (FormatException)
            {
                return message;
            }
        }
    }
}
