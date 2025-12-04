using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SystemModule.Pages
{
    public class TestResultsModel : PageModel
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public TestResultsModel(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        [BindProperty(SupportsGet = true)]
        public string ActiveTab { get; set; } = "apiFunctional";

        public List<ApiFunctionalResult> ApiFunctionalResults { get; set; } = new();
        public List<ApiPerformanceResult> ApiPerformanceResults { get; set; } = new();
        public List<UiTestResult> UiTestResults { get; set; } = new();


        public async Task OnGetAsync()
        {
            await LoadResults();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            // Button posts ActiveTab automatically
            await LoadResults();
            return Page();
        }


        private async Task LoadResults()
        {
            var client = _httpClientFactory.CreateClient("Jenkins");

            // TODO: Replace with real Jenkins integration

            
        }
    }


    // MODELS
    public class ApiFunctionalResult
    {
        public string BuildId { get; set; }
        public string Commit { get; set; }
        public string Branch { get; set; }
        public string Suite { get; set; }
        public string Name { get; set; }
        public string Status { get; set; }
        public string Duration { get; set; }
        public string Timestamp { get; set; }
    }

    public class ApiPerformanceResult
    {
        public int Tps { get; set; }
        public int AvgResponse { get; set; }
        public int MaxResponse { get; set; }
        public double ErrorPercent { get; set; }
        public int Throughput { get; set; }
    }

    public class UiTestResult
    {
        public string Scenario { get; set; }
        public string Step { get; set; }
        public string Browser { get; set; }
        public string Status { get; set; }
        public int Duration { get; set; }
        public string? Screenshot { get; set; }
    }
}
