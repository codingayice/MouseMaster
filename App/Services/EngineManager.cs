using System.Diagnostics;
using System.IO;
using System.Text;

namespace MouseMasterStudio.Services;

public sealed class EngineManager : IDisposable
{
    private readonly ConfigService _configService;
    private readonly object _sync = new();
    private Process? _process;
    private readonly List<string> _logs = [];

    public event Action<bool, int?>? StatusChanged;
    public event Action<string>? LogReceived;

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _process is { HasExited: false };
            }
        }
    }

    public int? CurrentPid
    {
        get
        {
            lock (_sync)
            {
                return _process is { HasExited: false } p ? p.Id : null;
            }
        }
    }

    public EngineManager(ConfigService configService)
    {
        _configService = configService;
    }

    public string? FindEngineExecutable()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "engine", "mousemaster-core.exe"),
            Path.Combine(AppContext.BaseDirectory, "engine", "mousemaster.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public IReadOnlyList<string> GetLogsSnapshot()
    {
        lock (_sync)
        {
            return _logs.ToArray();
        }
    }

    public void ClearLogs()
    {
        lock (_sync)
        {
            _logs.Clear();
        }
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_process is { HasExited: false }) return;

            KillStrayEngineProcesses();

            var exe = FindEngineExecutable();
            if (exe == null)
            {
                AppendLog("[错误] 未找到 mousemaster.exe 引擎文件。");
                StatusChanged?.Invoke(false, null);
                return;
            }

            if (!File.Exists(_configService.PropertiesPath))
            {
                _configService.Save(_configService.Load());
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = _configService.DataDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) AppendLog(e.Data); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) AppendLog(e.Data); };
            proc.Exited += (_, _) =>
            {
                AppendLog("[引擎] mousemaster 进程已停止。");
                StatusChanged?.Invoke(false, null);
            };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            _process = proc;

            AppendLog($"[引擎] 已静默启动 (PID={proc.Id})");
            StatusChanged?.Invoke(true, proc.Id);
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (_process != null)
            {
                try
                {
                    if (!_process.HasExited)
                    {
                        _process.Kill(true);
                        _process.WaitForExit(1500);
                    }
                }
                catch { }
                finally
                {
                    _process.Dispose();
                    _process = null;
                }
            }
            KillStrayEngineProcesses();
            StatusChanged?.Invoke(false, null);
        }
    }

    public void Restart()
    {
        Stop();
        Thread.Sleep(250);
        Start();
    }

    private static void KillStrayEngineProcesses()
    {
        int selfPid = Environment.ProcessId;
        foreach (var name in new[] { "mousemaster-core", "mousemaster" })
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (p.Id == selfPid) continue;
                    p.Kill(true);
                    p.WaitForExit(1000);
                }
                catch { }
                finally
                {
                    p.Dispose();
                }
            }
        }
    }

    private void AppendLog(string line)
    {
        var formatted = $"[{DateTime.Now:HH:mm:ss}] {line}";
        lock (_sync)
        {
            _logs.Add(formatted);
            if (_logs.Count > 400) _logs.RemoveAt(0);
        }
        LogReceived?.Invoke(formatted);
    }

    public void Dispose() => Stop();
}
