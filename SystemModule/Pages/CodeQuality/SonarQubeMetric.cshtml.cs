using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json.Linq;

namespace SystemModule.Pages.CodeQuality
{
    public class SonarQubeMetricModel : PageModel
    {
        private readonly IHttpClientFactory _httpFactory;

        public SonarQubeMetricModel(IHttpClientFactory httpFactory)
        {
            _httpFactory = httpFactory;
        }

        [BindProperty]
        public string Environment { get; set; } = "CRM-prod";

        public List<SonarMetric> Metrics { get; set; } = new();

        public async Task LoadAsync()
        {
            try
            {
                var client = _httpFactory.CreateClient("SonarQube");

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

        public async Task<IActionResult> OnPostChangeEnvironmentAsync()
        {
            await LoadAsync();
            return Page();
        }

        // Model class
        public record SonarMetric(string Label, string Value, bool BestValue);
    }
}
