using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json.Linq;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

public class ArtifactHistoryModel : PageModel
{
    private readonly HttpClient _jenkins;

    public ArtifactHistoryModel(IHttpClientFactory factory)
    {
        _jenkins = factory.CreateClient("Jenkins");  // From Program.cs
    }

    public List<ArtifactItem> Artifacts { get; set; } = new();
    public string JobName { get; set; } = "CRM-Prod";

    public async Task OnGet()
    {
        await LoadArtifacts();
    }

    public async Task<IActionResult> OnPostRefresh()
    {
        await LoadArtifacts();
        return Page();
    }

    // ---------------------------------------------------
    // Load artifacts directly from Jenkins
    // ---------------------------------------------------
    private async Task LoadArtifacts()
    {
        Artifacts = new List<ArtifactItem>();

        try
        {
            // 1️⃣ Get last 30 builds
            var buildsJson = await _jenkins.GetStringAsync(
                $"/job/{JobName}/api/json?tree=builds[number,timestamp,url]"
            );

            var builds = JObject.Parse(buildsJson)["builds"];

            if (builds == null)
                return;

            foreach (var build in builds)
            {
                var buildNumber = build["number"]?.ToString();
                var buildTimestamp = DateTimeOffset
                    .FromUnixTimeMilliseconds((long)build["timestamp"])
                    .UtcDateTime;

                // 3️⃣ Fetch artifacts inside build
                var artifactJson = await _jenkins.GetStringAsync(
                    $"/job/{JobName}/{buildNumber}/api/json?tree=artifacts[fileName,relativePath]"
                );

                var artifactsInsideBuild = JObject.Parse(artifactJson)["artifacts"];

                if (artifactsInsideBuild == null)
                    continue;

                foreach (var a in artifactsInsideBuild)
                {
                    var name = a["fileName"]?.ToString();
                    var path = a["relativePath"]?.ToString();

                    // 4️⃣ Jenkins does NOT give size — fetch HEAD request
                    long sizeKb = await GetArtifactSizeKb(buildNumber, path);

                    Artifacts.Add(new ArtifactItem
                    {
                        Name = name,
                        SizeKb = sizeKb,
                        Created = buildTimestamp,
                        BuildNumber = buildNumber,
                        RelativePath = path
                    });
                }
            }
        }
        catch
        {
            Artifacts = new List<ArtifactItem>();
        }
    }

    // ---------------------------------------------------
    // Fetch file size (HEAD request)
    // ---------------------------------------------------
    private async Task<long> GetArtifactSizeKb(string buildNumber, string path)
    {
        try
        {
            var url = $"{_jenkins.BaseAddress}job/{JobName}/{buildNumber}/artifact/{path}";
            using var req = new HttpRequestMessage(HttpMethod.Head, url);
            using var res = await _jenkins.SendAsync(req);

            if (res.Content.Headers.ContentLength.HasValue)
                return res.Content.Headers.ContentLength.Value / 1024;

            return 0;
        }
        catch
        {
            return 0;
        }
    }

    // ---------------------------------------------------
    // Download URL
    // ---------------------------------------------------
    public string GetArtifactUrl(ArtifactItem file)
    {
        return $"{_jenkins.BaseAddress}job/{JobName}/{file.BuildNumber}/artifact/{file.RelativePath}";
    }

    public string GetLogUrl(ArtifactItem file)
    {
        var logName = $"build-info-{file.BuildNumber}.txt";
        return $"{_jenkins.BaseAddress}job/{JobName}/{file.BuildNumber}/artifact/artifacts/{logName}";
    }

    public string FormatSize(double kb)
    {
        return $"{kb:0.00} KB";
    }
}


// ---------------------------------------------------
// Final Model (supports Jenkins data)
// ---------------------------------------------------
public class ArtifactItem
{
    public string Name { get; set; }
    public double SizeKb { get; set; }
    public DateTime Created { get; set; }

    public string BuildNumber { get; set; }
    public string RelativePath { get; set; }
}
