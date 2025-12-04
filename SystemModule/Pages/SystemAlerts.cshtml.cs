using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Management;

public class SystemAlertsModel : PageModel
{
    private readonly HttpClient _http;

    public SystemAlertsModel(IHttpClientFactory factory)
    {
        _http = factory.CreateClient();
    }

    // Local App Server Metrics
    public List<DriveMetric> Drives { get; set; } = new();
    public Dictionary<string, int> Summary { get; set; } = new();
    public List<SystemAlert> Alerts { get; set; } = new();

    // Remote DB Server Metrics
    public ServerMetrics DbServer { get; set; }

    // Combined Results
    public List<SystemAlert> CombinedAlerts { get; set; } = new();
    public Dictionary<string, int> CombinedSummary { get; set; } = new();

    public bool IsAdmin { get; set; } = true;

    public async Task OnGet()
    {
        // Load app server metrics (local)
        LoadLocalMetrics();

        // Load DB Server metrics (remote)
        DbServer = await LoadRemoteMetrics("http://120.138.28.170/api/v1/system/metrics");

        // Combine both
        BuildCombined();
    }

    // -------------------------------------------------------------------
    // LOCAL APP SERVER METRICS
    // -------------------------------------------------------------------
    private void LoadLocalMetrics()
    {
        Drives = DriveInfo.GetDrives()
            .Where(d => d.IsReady)
            .Select(d => new DriveMetric
            {
                Name = d.Name,
                Total = $"{Math.Round(d.TotalSize / 1e9, 2)} GB",
                Free = $"{Math.Round(d.TotalFreeSpace / 1e9, 2)} GB",
                Usage = (int)(100 - ((double)d.TotalFreeSpace / d.TotalSize * 100))
            })
            .ToList();

        int cpu = GetCpuUsage();
        int ram = GetRamUsage();

        Alerts = new List<SystemAlert>();
        int alertId = 1;

        foreach (var d in Drives)
        {
            if (d.Usage > 90)
            {
                Alerts.Add(new SystemAlert
                {
                    Id = alertId++,
                    Message = $"Drive {d.Name} is {d.Usage}% full (App Server)",
                    Severity = "High",
                    Timestamp = DateTime.Now
                });
            }
        }

        if (ram > 85)
        {
            Alerts.Add(new SystemAlert
            {
                Id = alertId++,
                Message = $"RAM usage is at {ram}% (App Server)",
                Severity = "Medium",
                Timestamp = DateTime.Now
            });
        }

        Summary = new Dictionary<string, int>
        {
            { "critical", Alerts.Count(x => x.Severity == "High") },
            { "cpu", cpu },
            { "ram", ram },
            { "failures", 0 }
        };
    }

    // -------------------------------------------------------------------
    // REMOTE DB SERVER METRICS (CALL API)
    // -------------------------------------------------------------------
    private async Task<ServerMetrics> LoadRemoteMetrics(string url)
    {
        try
        {
            return await _http.GetFromJsonAsync<ServerMetrics>(url);
        }
        catch
        {
            return new ServerMetrics
            {
                Drives = new(),
                Alerts = new()
                {
                    new SystemAlert
                    {
                        Id = 999,
                        Message = "Cannot contact DB Server",
                        Severity = "High",
                        Timestamp = DateTime.Now
                    }
                },
                Summary = new()
                {
                    { "critical", 1 },
                    { "cpu", 0 },
                    { "ram", 0 },
                    { "failures", 1 }
                }
            };
        }
    }

    // -------------------------------------------------------------------
    // MERGE LOCAL + REMOTE
    // -------------------------------------------------------------------
    private void BuildCombined()
    {
        CombinedAlerts =
            Alerts
            .Concat(DbServer.Alerts)
            .OrderByDescending(a => a.Timestamp)
            .ToList();

        CombinedSummary = new Dictionary<string, int>
        {
            { "critical", CombinedAlerts.Count(a => a.Severity == "High") },
            { "cpu", (Summary["cpu"] + DbServer.Summary["cpu"]) / 2 },
            { "ram", (Summary["ram"] + DbServer.Summary["ram"]) / 2 },
            { "failures", Summary["failures"] + DbServer.Summary["failures"] }
        };
    }

    // -------------------------------------------------------------------
    // LOCAL CPU & RAM
    // -------------------------------------------------------------------
    private int GetCpuUsage()
    {
        var start = Process.GetCurrentProcess().TotalProcessorTime;
        var startTime = DateTime.UtcNow;

        Thread.Sleep(500);

        var end = Process.GetCurrentProcess().TotalProcessorTime;
        var endTime = DateTime.UtcNow;

        double cpuUsed = (end - start).TotalMilliseconds;
        double totalMs = (endTime - startTime).TotalMilliseconds * Environment.ProcessorCount;

        return (int)Math.Round(cpuUsed / totalMs * 100);
    }

    private int GetRamUsage()
    {
        var searcher = new ManagementObjectSearcher(
            "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");

        var info = searcher.Get().Cast<ManagementObject>().FirstOrDefault();
        if (info == null) return 0;

        double total = Convert.ToDouble(info["TotalVisibleMemorySize"]);
        double free = Convert.ToDouble(info["FreePhysicalMemory"]);
        return (int)(((total - free) / total) * 100);
    }
}

// -------------------------------------------------------
// MODELS (same as before, plus ServerMetrics container)
// -------------------------------------------------------
public class ServerMetrics
{
    public List<DriveMetric> Drives { get; set; }
    public Dictionary<string, int> Summary { get; set; }
    public List<SystemAlert> Alerts { get; set; }
}

public class DriveMetric
{
    public string Name { get; set; }
    public string Total { get; set; }
    public string Free { get; set; }
    public int Usage { get; set; }
}

public class SystemAlert
{
    public int Id { get; set; }
    public string Message { get; set; }
    public string Severity { get; set; }
    public DateTime Timestamp { get; set; }
    public bool Acknowledged { get; set; }
}
