using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Threading;
using System.Web.Http;

namespace RemoteServer.Controllers
{
    [RoutePrefix("api/v1/system")]
    public class SystemMetricsController : ApiController
    {
        // GET api/v1/system/metrics
        [HttpGet]
        [Route("metrics")]
        public IHttpActionResult GetSystemMetrics()
        {
            try
            {
                var drives = DriveInfo.GetDrives()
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

                var alerts = new List<SystemAlert>();
                int alertId = 1;

                // Drive alerts
                foreach (var d in drives)
                {
                    if (d.Usage > 90)
                    {
                        alerts.Add(new SystemAlert
                        {
                            Id = alertId++,
                            Message = $"Drive {d.Name} is {d.Usage}% full",
                            Severity = "High",
                            Timestamp = DateTime.Now
                        });
                    }
                }

                // RAM alert
                if (ram > 85)
                {
                    alerts.Add(new SystemAlert
                    {
                        Id = alertId++,
                        Message = $"RAM usage is at {ram}%",
                        Severity = "Medium",
                        Timestamp = DateTime.Now
                    });
                }

                var summary = new Dictionary<string, int>
                {
                    { "critical", alerts.Count(a => a.Severity == "High") },
                    { "cpu", cpu },
                    { "ram", ram },
                    { "failures", 0 }
                };

                return Ok(new
                {
                    drives,
                    summary,
                    alerts
                });
            }
            catch (Exception ex)
            {
                return InternalServerError(ex);
            }
        }


        // -------------------------------------------------------
        // Helpers for CPU & RAM (compatible with .NET Framework)
        // -------------------------------------------------------

        private int GetCpuUsage()
        {
            var startCpu = Process.GetCurrentProcess().TotalProcessorTime;
            var startTime = DateTime.UtcNow;

            Thread.Sleep(500);

            var endCpu = Process.GetCurrentProcess().TotalProcessorTime;
            var endTime = DateTime.UtcNow;

            double cpuUsedMs = (endCpu - startCpu).TotalMilliseconds;
            double totalMs = (endTime - startTime).TotalMilliseconds * Environment.ProcessorCount;

            double cpuUsage = cpuUsedMs / totalMs * 100;

            return (int)Math.Round(cpuUsage);
        }


        private int GetRamUsage()
        {
            var searcher = new ManagementObjectSearcher(
                "SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");

            var info = searcher.Get().Cast<ManagementObject>().FirstOrDefault();

            if (info != null)
            {
                double total = Convert.ToDouble(info["TotalVisibleMemorySize"]);
                double free = Convert.ToDouble(info["FreePhysicalMemory"]);
                return (int)(((total - free) / total) * 100);
            }

            return 0;
        }
    }

    // ===================================================
    // MODELS
    // ===================================================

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
    }
}
