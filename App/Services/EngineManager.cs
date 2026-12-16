using System.Diagnostics;
using System.IO;
using System.Text;

namespace MouseMasterStudio.Services;

public sealed class EngineManager : IDisposable
{
    private readonly ConfigService _configService;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _restartGate = new(1, 1);
    private Process? _process;
    private readonly List<string> _logs = [];
    private readonly string _logFilePath;
    private volatile bool _intentionalStop;
    private volatile bool _disposed;
    private int _consecutiveCrashCount;
    private DateTime _lastStartUtc = DateTime.MinValue;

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
        _logFilePath = Path.Combine(_configService.DataDir, "engine.log");
        TryTrimLogFile();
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
            if (_disposed) return;
            if (_process is { HasExited: false }) return;

            _intentionalStop = false;
            KillStrayEngineProcesses();

            var exe = FindEngineExecutable();
            if (exe == null)
            {
                AppendLog("[错误] 未找到 mousemaster-core.exe 引擎文件。");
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
                Arguments = $"--configuration-file=\"{_configService.PropertiesPath}\"",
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
            proc.Exited += (_, _) => HandleProcessExited(proc);

            try
            {
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                _process = proc;
                _lastStartUtc = DateTime.UtcNow;

                AppendLog($"[引擎] 已静默启动 (PID={proc.Id})");
                StatusChanged?.Invoke(true, proc.Id);
            }
            catch (Exception ex)
            {
                AppendLog($"[错误] 启动引擎失败：{ex.Message}");
                StatusChanged?.Invoke(false, null);
                try { proc.Dispose(); } catch { }
            }
        }
    }

    private void HandleProcessExited(Process exitedProc)
    {
        int exitCode = -1;
        try { exitCode = exitedProc.ExitCode; } catch { }

        bool shouldRecover = false;
        lock (_sync)
        {
            if (ReferenceEquals(_process, exitedProc))
            {
                _process = null;
            }

            if (!_intentionalStop && !_disposed)
            {
                if ((DateTime.UtcNow - _lastStartUtc).TotalSeconds > 15)
                {
                    _consecutiveCrashCount = 0;
                }
                _consecutiveCrashCount++;
                shouldRecover = _consecutiveCrashCount <= 3;
            }
        }

        AppendLog($"[引擎] mousemaster-core 进程已停止 (ExitCode={exitCode})。");
        StatusChanged?.Invoke(false, null);

        if (shouldRecover)
        {
            int attempt = _consecutiveCrashCount;
            AppendLog($"[引擎] 检测到异常退出，将在 1.2 秒后尝试自动恢复（第 {attempt}/3 次）...");
            _ = Task.Run(async () =>
            {
                await Task.Delay(1200).ConfigureAwait(false);
                if (!_intentionalStop && !_disposed)
                {
                    await RestartAsync().ConfigureAwait(false);
                }
            });
        }
    }

    public void Stop()
    {
        Process? procToStop;
        lock (_sync)
        {
            _intentionalStop = true;
            procToStop = _process;
            _process = null;
        }

        if (procToStop != null)
        {
            try
            {
                if (!procToStop.HasExited)
                {
                    procToStop.Kill(true);
                    procToStop.WaitForExit(1500);
                }
            }
            catch { }
            finally
            {
                try { procToStop.Dispose(); } catch { }
            }
        }

        KillStrayEngineProcesses();
        StatusChanged?.Invoke(false, null);
    }

    public void Restart()
    {
        _restartGate.Wait();
        try
        {
            if (_disposed) return;
            Stop();
            Thread.Sleep(200);
            if (!_disposed)
            {
                Start();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[错误] 重启引擎异常：{ex.Message}");
        }
        finally
        {
            _restartGate.Release();
        }
    }

    public async Task RestartAsync()
    {
        try
        {
            await _restartGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_disposed) return;
                await Task.Run(Stop).ConfigureAwait(false);
                await Task.Delay(200).ConfigureAwait(false);
                if (!_disposed)
                {
                    await Task.Run(Start).ConfigureAwait(false);
                }
            }
            finally
            {
                _restartGate.Release();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[错误] 异步重启引擎异常：{ex.Message}");
        }
    }

    private static void KillStrayEngineProcesses()
    {
        foreach (var p in Process.GetProcessesByName("mousemaster-core"))
        {
            try
            {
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

    private void TryTrimLogFile()
    {
        try
        {
            if (File.Exists(_logFilePath) && new FileInfo(_logFilePath).Length > 256 * 1024)
            {
                File.WriteAllText(_logFilePath, "", Encoding.UTF8);
            }
        }
        catch { }
    }

    private void AppendLog(string line)
    {
        var formatted = $"[{DateTime.Now:HH:mm:ss}] {line}";
        lock (_sync)
        {
            _logs.Add(formatted);
            if (_logs.Count > 400) _logs.RemoveAt(0);
            try
            {
                File.AppendAllText(_logFilePath, formatted + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
        LogReceived?.Invoke(formatted);
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
        _restartGate.Dispose();
    }
}
