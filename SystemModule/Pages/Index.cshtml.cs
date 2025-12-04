using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json.Linq;
using SystemModule.Pages.CodeQuality;
using static SystemModule.Pages.CodeQuality.SonarQubeMetricModel;

namespace SystemModule.Pages
{
    public class IndexModel : PageModel
    {
        private readonly ILogger<IndexModel> _logger;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;
        private readonly JenkinsService _jenkins;

        // BIND environment for Sonar dropdown
        [BindProperty]
        public string Environment { get; set; } = "CRM-prod";

        // Sonar / Jenkins Models
        public SonarQubeMetricModel SonarModel { get; set; }
        public List<SonarMetric> Metrics { get; set; } = new();
        public List<JenkinsBuild> JenkinsBuilds { get; set; } = new();
        public List<DeploymentRow> DeploymentRows { get; set; }

        public DeploymentChartData Chart { get; set; } = new();


        [BindProperty]
        public FilterPanelModel Filters { get; set; } = new();
        public DashboardCounts Counts { get; set; } = new DashboardCounts();


        public IndexModel(
            ILogger<IndexModel> logger,
            IHttpClientFactory httpFactory,
            IConfiguration config,
            JenkinsService jenkins)
        {
            _logger = logger;
            _httpFactory = httpFactory;
            _config = config;
            _jenkins = jenkins;

            SonarModel = new SonarQubeMetricModel(_httpFactory);
        }



        public async Task OnGet()
        {
            // 1. Load Sonar Metrics
            await LoadSonarCodeAsync();

            // 2. Load real Jenkins job names
            Filters.AppList = await _jenkins.GetJobNamesAsync();

            // 3. Load builds from default job
            JenkinsBuilds = await _jenkins.GetBuildsAsync(Environment);

            Counts.Success = JenkinsBuilds.Count(b => b.Result == "SUCCESS");
            Counts.Failed = JenkinsBuilds.Count(b => b.Result == "FAILURE");
            Counts.Rollback = JenkinsBuilds.Count(b => b.Result == "ROLLBACK");
            Counts.SmokeFailures = JenkinsBuilds.Count(b => b.Result == "SMOKE_FAILURE");

            // 4. Convert builds → DeploymentRows for table
            DeploymentRows = JenkinsBuilds.Select(b => new DeploymentRow
            {
                BuildId = b.Number.ToString(),
                Application = "CRM-App",
                Environment = "Prod",
                DeploymentDate = b.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                Status = b.Result,
                NotesLink = b.Url
            }).ToList();

            BuildChart();

        }

        public async Task<IActionResult> OnPostAsync()
        {
            return Page();
        }

        public async Task LoadSonarCodeAsync()
        {
            try
            {
                var client = _httpFactory.CreateClient("SonarQube");

                if (string.IsNullOrEmpty(Environment))
                {
                    Environment = "CRM-prod";
                }

                var response = await client.GetAsync(
                    $"measures/component?component={Environment}&metricKeys=coverage,bugs,code_smells,duplicated_lines_density,security_rating,vulnerabilities,sqale_rating,reliability_rating"
                );


                var jsonString = await response.Content.ReadAsStringAsync();

                var json = JObject.Parse(jsonString);

                var measures = json["component"]?["measures"]?.ToList() ?? new List<JToken>();

                Metrics = measures.Select(m =>
                {
                    string metricName = m["metric"]?.ToString() ?? "";
                    string label = metricName switch
                    {
                        "coverage" => "Coverage (%)",
                        "bugs" => "Bugs",
                        "code_smells" => "Code Smells",
                        "duplicated_lines_density" => "Duplication (%)",
                        "security_rating" => "Security Rating",
                        "vulnerabilities" => "Vulnerabilities",
                        "sqale_rating" => "Sqale Rating",
                        "reliability_rating" => "Reliability Rating",
                        _ => metricName
                    };

                    return new SonarMetric(
                         Label: label,
                         Value: m["value"]?.ToString() ?? "0",
                         BestValue: m["bestValue"]?.ToObject<bool>() ?? false
                     );

                }).ToList();

                SonarModel.Environment = Environment;
            }
            catch
            {
                // fallback default
                Metrics = new()
                {
                    new("Coverage (%)", "0", false),
                    new("Bugs", "0", false),
                    new("Reliability Rating", "0", false),
                    new("Code Smells", "0", false),
                    new("Duplication (%)", "0", false),
                    new("Security Rating", "0", false),
                    new("Vulnerabilities", "0", false),
                    new("Sqale Rating", "0", true),
                };
            }
        }


        public async Task<IActionResult> OnPostFilterAsync()
        {
            // Re-load builds based on filter
            await LoadFilteredDataAsync();

            // 1. Load Sonar Metrics
            await LoadSonarCodeAsync();

            return Page();
        }


        public async Task LoadFilteredDataAsync()
        {
            var app = string.IsNullOrEmpty(Filters.App) ? "CRM-prod" : Filters.App;

            var builds = await _jenkins.GetBuildsAsync(app);

            // DATE FILTER
            if (Filters.Date == "last7")
                builds = builds.Where(b => b.Timestamp >= DateTime.Now.AddDays(-7)).ToList();

            if (Filters.Date == "last30")
                builds = builds.Where(b => b.Timestamp >= DateTime.Now.AddDays(-30)).ToList();

            // ENV filter (if you actually store env)
            if (!string.IsNullOrEmpty(Filters.Env))
                builds = builds.ToList();

            // Compare (Week/Month) — optional logic here


            // Update counts + table + chart
            DeploymentRows = builds.Select(b => new DeploymentRow
            {
                BuildId = b.Number.ToString(),
                Application = app,
                Environment = "Prod",
                DeploymentDate = b.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                Status = b.Result,
                NotesLink = b.Url
            }).ToList();

            Counts.Success = builds.Count(b => b.Result == "SUCCESS");
            Counts.Failed = builds.Count(b => b.Result == "FAILURE");
            Counts.Rollback = builds.Count(b => b.Result == "ROLLBACK");
            Counts.SmokeFailures = builds.Count(b => b.Result == "SMOKE_FAILURE");

            JenkinsBuilds = builds;

            BuildChart();
        }

        private void BuildChart()
        {
            var groups = DeploymentRows
                .GroupBy(x => x.DeploymentDate.Substring(0, 10))   // yyyy-MM-dd
                .OrderBy(x => x.Key);

            Chart = new DeploymentChartData();

            foreach (var g in groups)
            {
                Chart.Labels.Add(g.Key);
                Chart.Success.Add(g.Count(x => x.Status.Equals("SUCCESS", StringComparison.OrdinalIgnoreCase)));
                Chart.Failed.Add(g.Count(x => x.Status.Equals("FAILURE", StringComparison.OrdinalIgnoreCase)));
                Chart.Rollback.Add(g.Count(x => x.Status.Equals("ROLLBACK", StringComparison.OrdinalIgnoreCase)));
                Chart.Smoke.Add(g.Count(x => x.Status.Equals("SMOKE", StringComparison.OrdinalIgnoreCase)));
            }
        }




        public async Task<IActionResult> OnPostChangeEnvironmentAsync()
        {
            // 1. Load Sonar Metrics
            await LoadSonarCodeAsync();

            // Re-load builds based on filter
            await LoadFilteredDataAsync();
            return Page();
        }

    }

    public class DashboardCounts
    {
        public int Success { get; set; }
        public int Failed { get; set; }
        public int Rollback { get; set; }
        public int SmokeFailures { get; set; }
    }

    public class MetricCardVM
    {
        public string Label { get; set; }
        public int Count { get; set; }
    }

    public class FilterPanelModel
    {
        public string Date { get; set; }
        public string App { get; set; }
        public string Env { get; set; }
        public string Compare { get; set; }

        public List<string> AppList { get; set; } = new();
    }


    public class DeploymentRow
    {
        public string BuildId { get; set; }
        public string Application { get; set; }
        public string Environment { get; set; }
        public string DeploymentDate { get; set; }
        public string Status { get; set; }
        public string NotesLink { get; set; }
    }

    public class DeploymentChartData
    {
        public List<string> Labels { get; set; } = new();
        public List<int> Success { get; set; } = new();
        public List<int> Failed { get; set; } = new();
        public List<int> Rollback { get; set; } = new();
        public List<int> Smoke { get; set; } = new();
    }



}
