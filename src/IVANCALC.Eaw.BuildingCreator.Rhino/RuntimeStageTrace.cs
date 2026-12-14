using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace IVANCALC.BuildingCreator.Rhino
{
    internal sealed class RuntimeStageTrace : IDisposable
    {
        public static readonly string TracePath = Path.Combine(
            Path.GetTempPath(),
            "IVANCALC_BuildingCreator_runtime_trace.log");

        private readonly Stopwatch _total = Stopwatch.StartNew();
        private Stopwatch _stage = Stopwatch.StartNew();
        private string _currentStage = "startup";

        private RuntimeStageTrace()
        {
            TryReset(
                "START " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) +
                " | PID " + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture));
        }

        public static RuntimeStageTrace Start() => new RuntimeStageTrace();

        public void Begin(string stage)
        {
            _currentStage = stage ?? "unknown";
            _stage = Stopwatch.StartNew();
            TryWrite("BEGIN " + _currentStage);
        }

        public void End()
        {
            _stage.Stop();
            TryWrite(
                "END " + _currentStage + " | " +
                _stage.Elapsed.TotalSeconds.ToString("F3", CultureInfo.InvariantCulture) + " s");
        }

        public void Complete()
        {
            _total.Stop();
            TryWrite("COMPLETE | " + _total.Elapsed.TotalSeconds.ToString("F3", CultureInfo.InvariantCulture) + " s");
        }

        public void Dispose()
        {
            if (_total.IsRunning)
            {
                _total.Stop();
                TryWrite(
                    "STOPPED DURING " + _currentStage + " | " +
                    _total.Elapsed.TotalSeconds.ToString("F3", CultureInfo.InvariantCulture) + " s");
            }
        }

        private static void TryReset(string line)
        {
            try
            {
                File.WriteAllText(
                    TracePath,
                    line + Environment.NewLine);
            }
            catch
            {
                // Diagnostics must never affect the calculation.
            }
        }

        private static void TryWrite(string line)
        {
            try
            {
                File.AppendAllText(
                    TracePath,
                    line + Environment.NewLine);
            }
            catch
            {
                // Diagnostics must never affect the calculation.
            }
        }
    }
}
