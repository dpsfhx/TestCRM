using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Diagnostics;

public class AdminAndEnvironmentModel : PageModel
{
    private readonly HttpClient _http;

    public AdminAndEnvironmentModel(IHttpClientFactory factory)
    {
        _http = factory.CreateClient();
    }

    public List<EnvironmentStatus> Environments { get; set; } = new();

    public async Task OnGet()
    {
        LoadDefaultEnvironments();
        await RefreshAll();
    }

    private void LoadDefaultEnvironments()
    {
        Environments = new List<EnvironmentStatus>
        {
            new("Main Website",     "https://fhx.co.nz"),
            new("Prod CRM",         "https://crm.fhx.co.nz"),
            new("Prod LoanApp",     "https://loanapp.fhx.co.nz"),
            new("Prod LoanApp API", "https://api.fhx.co.nz/api/home/ping"),
            new("Prod MAP",         "https://fhx.co.nz/map")
        };
    }

    private async Task RefreshAll()
    {
        foreach (var env in Environments)
        {
            await CheckEnvironment(env);
        }
    }

    // -----------------------------------------------------
    // Equivalent of old SonarQubeController: /checkhealth
    // -----------------------------------------------------
    private async Task CheckEnvironment(EnvironmentStatus env)
    {
        try
        {
            var sw = Stopwatch.StartNew();

            var response = await _http.GetAsync(env.Url);
            sw.Stop();

            var latency = sw.ElapsedMilliseconds;
            var statusCode = (int)response.StatusCode;

            env.Latency = latency > 0 ? $"{latency} ms" : "Timeout";
            env.LastChecked = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            env.Mode = "Live";
            env.Uptime = "99.9%"; // same placeholder from old controller

            if (statusCode == 200 && latency < 1000)
                env.Status = "✅ OK";
            else if (statusCode == 200 && latency < 3000)
                env.Status = "⚠ SLOW";
            else
                env.Status = "❌ ERROR";
        }
        catch
        {
            env.Status = "❌ ERROR";
            env.Latency = "Timeout";
            env.Mode = "Offline";
            env.Uptime = "N/A";
            env.LastChecked = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }
    }

    public string GetStatusClass(string status)
    {
        if (string.IsNullOrEmpty(status)) return "text-red-600 font-semibold";
        if (status.Contains("OK")) return "text-green-600 font-bold";
        if (status.Contains("SLOW")) return "text-yellow-600 font-semibold";
        return "text-red-600 font-semibold";
    }
}


// -----------------------------------------------------
// Environment model 
// -----------------------------------------------------
public class EnvironmentStatus
{
    public string Name { get; set; }
    public string Url { get; set; }

    public string Status { get; set; } = "";
    public string Latency { get; set; } = "";
    public string Mode { get; set; } = "";
    public string Uptime { get; set; } = "";
    public string LastChecked { get; set; } = "";

    public EnvironmentStatus(string name, string url)
    {
        Name = name;
        Url = url;
    }
}
