using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net.Http.Headers;
using System.Text;

namespace SystemModule.Pages.CodeQuality
{
    public class GitHubSecurityViewModel : PageModel
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly string _org = "fhxiplimited";

        // Store token in appsettings.json → "GitHub:Token"
        private readonly string _token;

        public GitHubSecurityViewModel(IHttpClientFactory httpFactory, IConfiguration config)
        {
            _httpFactory = httpFactory;
            _token = config["GitHub:Token"];
        }

        // ------------------ View Model ------------------
        [BindProperty]
        public string SelectedRepo { get; set; }

        public List<string> RepositoryList { get; set; } = new()
        {
            "FHXMasterWebsite",
            "FHXLoan",
            "FHXCMSPortal",
            "FHXMAPPortal",
            "FHXServerManager"
        };

        public List<VulnerabilityCard> Vulnerabilities { get; set; } = new();
        public List<GitHubAlert> Alerts { get; set; } = new();

        public bool IsLoading { get; set; }

        public string GitHubDashboardUrl { get; set; } =
            "https://github.com/orgs/fhxiplimited/security/assessments";

        public async Task OnGetAsync()
        {
            // initial blank load, no repo selected
        }

        public async Task<IActionResult> OnPostChangeRepoAsync()
        {
            if (string.IsNullOrWhiteSpace(SelectedRepo))
                return Page();

            await LoadGitHubSecurityAsync();
            return Page();
        }

        // =====================================================
        // Load Scan Data (CRITICAL/HIGH/MED/LOW + Alerts)
        // =====================================================
        public async Task LoadGitHubSecurityAsync()
        {
            IsLoading = true;

            try
            {
                var severityCounts = await GetSeverityCountsAsync(SelectedRepo);
                var alerts = await GetVulnerabilitiesAsync(SelectedRepo);

                Vulnerabilities = new()
                {
                    new VulnerabilityCard("critical", severityCounts["CRITICAL"], "text-danger"),
                    new VulnerabilityCard("high",     severityCounts["HIGH"],     "text-warning"),
                    new VulnerabilityCard("medium",   severityCounts["MODERATE"], "text-primary"),
                    new VulnerabilityCard("low",      severityCounts["LOW"],      "text-muted")
                };

                Alerts = alerts.Select(a => new GitHubAlert
                {
                    Message = a,
                    Age = 0 // (you can compute age from GitHub response if you want)
                }).ToList();
            }
            finally
            {
                IsLoading = false;
            }
        }

        // =====================================================
        // GitHub Client Helper
        // =====================================================
        private HttpClient CreateGitHubClient()
        {
            var client = _httpFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("fhx-github-scanner");
            client.DefaultRequestHeaders.Accept.Clear();
            client.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github.vixen-preview+json"));

            return client;
        }

        // =====================================================
        // Severity Count Logic (same as old controller)
        // =====================================================
        private async Task<Dictionary<string, int>> GetSeverityCountsAsync(string repo)
        {
            var query = @"
                query ($owner: String!, $name: String!, $after: String) {
                  repository(owner: $owner, name: $name) {
                    vulnerabilityAlerts(first: 100, after: $after, states: OPEN) {
                      pageInfo { hasNextPage endCursor }
                      nodes {
                        securityVulnerability { severity }
                      }
                    }
                  }
                }";

            var counts = new Dictionary<string, int>
            {
                {"CRITICAL", 0},
                {"HIGH", 0},
                {"MODERATE", 0},
                {"LOW", 0}
            };

            var client = CreateGitHubClient();

            string cursor = null;
            bool more = true;

            while (more)
            {
                var body = new
                {
                    query,
                    variables = new { owner = _org, name = repo, after = cursor }
                };

                var res = await client.PostAsync(
                    "https://api.github.com/graphql",
                    new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json")
                );

                var json = JObject.Parse(await res.Content.ReadAsStringAsync());
                var alerts = json["data"]?["repository"]?["vulnerabilityAlerts"];

                if (alerts?["nodes"] != null)
                {
                    foreach (var n in alerts["nodes"])
                    {
                        var sev = n["securityVulnerability"]?["severity"]?.ToString();
                        if (sev != null && counts.ContainsKey(sev))
                            counts[sev]++;
                    }
                }

                more = alerts?["pageInfo"]?["hasNextPage"]?.Value<bool>() ?? false;
                cursor = alerts?["pageInfo"]?["endCursor"]?.ToString();
            }

            return counts;
        }

        // =====================================================
        // GitHub Alerts Logic (same as old controller)
        // =====================================================
        private async Task<List<string>> GetVulnerabilitiesAsync(string repo)
        {
            var query = @"
                query ($owner: String!, $name: String!) {
                  repository(owner: $owner, name: $name) {
                    vulnerabilityAlerts(first: 100, states: OPEN) {
                      nodes {
                        securityVulnerability {
                          severity
                          advisory {
                            summary
                            identifiers { type value }
                          }
                        }
                      }
                    }
                  }
                }";

            var body = new
            {
                query,
                variables = new { owner = _org, name = repo }
            };

            var client = CreateGitHubClient();

            var res = await client.PostAsync(
                "https://api.github.com/graphql",
                new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json")
            );

            var json = JObject.Parse(await res.Content.ReadAsStringAsync());
            var nodes = json["data"]?["repository"]?["vulnerabilityAlerts"]?["nodes"];

            var alerts = new List<string>();

            if (nodes != null)
            {
                foreach (var node in nodes)
                {
                    var vuln = node["securityVulnerability"];
                    string severity = vuln?["severity"]?.ToString();
                    string summary = vuln?["advisory"]?["summary"]?.ToString();

                    string cve = vuln["advisory"]?["identifiers"]
                        ?.FirstOrDefault(i => i["type"]?.ToString() == "CVE")?["value"]?.ToString()
                        ?? "GHSA";

                    alerts.Add($"[{severity}] {cve}: {summary}");
                }
            }

            return alerts;
        }

        internal async Task LoadAsync()
        {
            if (string.IsNullOrEmpty(SelectedRepo)) 
            {
                SelectedRepo = "FHXMasterWebsite";
            }
            
            await LoadGitHubSecurityAsync();
        }
    }

    // ------------------ POCO models ------------------
    public record VulnerabilityCard(string Severity, int Count, string ColorClass);

    public class GitHubAlert
    {
        public string Message { get; set; }
        public int Age { get; set; }
    }
}
