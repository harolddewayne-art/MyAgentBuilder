using System;
using System.IO;
using Serilog;
using Serilog.Events;

namespace Utilities
{
    public class Logger
    {
        private readonly string _logDir;
        private readonly string _logFile;

        public Logger()
        {
            _logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyAgentBuilder");
            Directory.CreateDirectory(_logDir);
            _logFile = Path.Combine(_logDir, $"run_{DateTime.Now:yyyyMMdd_HHmmss}.log");

            // Configure Serilog to write structured logs to a rolling file (daily)
            global::Serilog.Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.File(_logFile, rollingInterval: RollingInterval.Day, restrictedToMinimumLevel: LogEventLevel.Information, outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] {Message:lj}{NewLine}{Exception}")
                .CreateLogger();

            global::Serilog.Log.Information("Logger initialized. Log file: {LogFile}", _logFile);
        }

        public void Log(string message)
        {
            try
            {
                global::Serilog.Log.Information("{Message}", message);
            }
            catch { /* best-effort logging */ }
        }

        public string LogFilePath => _logFile;
    }
}
