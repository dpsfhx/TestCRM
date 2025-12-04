using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SystemModule.Pages.CodeQuality;

namespace SystemModule.Pages
{
    public class CodeQualityModel : PageModel
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;

        [BindProperty]
        public string SelectedRepo { get; set; }

        [BindProperty]
        public string Environment { get; set; } = "CRM-prod";

        public CodeQualityModel(IHttpClientFactory httpFactory, IConfiguration config)
        {
            _httpFactory = httpFactory;
            _config = config;

            // Initialize and load SonarQube metrics
            SonarModel = new SonarQubeMetricModel(_httpFactory);


            // Initialize GitHub model
            GitHubModel = new GitHubSecurityViewModel(_httpFactory, _config);
        }

        public string LastUpdated { get; set; }
        public SonarQubeMetricModel SonarModel { get; set; }
        public GitHubSecurityViewModel GitHubModel { get; set; }

        public async Task OnGetAsync()
        {
            LastUpdated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

           
            await SonarModel.LoadAsync();

            await GitHubModel.LoadAsync();
        }

        public async Task<IActionResult> OnPostChangeRepoAsync()
        {
            if (string.IsNullOrWhiteSpace(SelectedRepo))
                return Page();

            GitHubModel.SelectedRepo = SelectedRepo;
            await GitHubModel.LoadAsync();

            await SonarModel.LoadAsync();
            return Page();
        }

        public async Task<IActionResult> OnPostChangeEnvironmentAsync()
        {
            SonarModel.Environment = Environment;

            await SonarModel.LoadAsync();
            await GitHubModel.LoadAsync();
            return Page();
        }
    }

}
