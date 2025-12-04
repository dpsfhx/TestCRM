using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text;

namespace SystemModule.Pages
{
    public class JenkinsLogsModel : PageModel
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public JenkinsLogsModel(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        [BindProperty(SupportsGet = true)]
        public string SelectedEnv { get; set; } = "FHX-CRM";

        public string LogsHtml { get; set; } = "";
        public string LogsPlain { get; set; } = "";

        public string? BuildNumber { get; set; }

        public async Task OnGetAsync()
        {
            await LoadLogsAsync();
        }

        // HANDLER 1: refresh (env change)
        public async Task<IActionResult> OnPostRefreshAsync()
        {
            await LoadLogsAsync();
            return Page();
        }

        // HANDLER 2: Download
        public async Task<IActionResult> OnPostDownloadAsync()
        {
            await LoadLogsAsync();

            var bytes = Encoding.UTF8.GetBytes(LogsPlain);
            var fileName = $"{SelectedEnv}_build_log.txt";

            return File(bytes, "text/plain", fileName);
        }

        private async Task LoadLogsAsync()
        {
            var client = _httpClientFactory.CreateClient("Jenkins");
            var env = "CRM-Prod";
            var response = await client.GetAsync($"/job/{env}/lastBuild/consoleText");

            if (!response.IsSuccessStatusCode)
            {
                LogsPlain = "Error retrieving logs.";
                LogsHtml = LogsPlain;
                return;
            }

            string raw = await response.Content.ReadAsStringAsync();

            LogsPlain = raw;
            LogsHtml = raw.Replace("\r\n", "<br>").Replace("\n", "<br>");
        }
    }
}
