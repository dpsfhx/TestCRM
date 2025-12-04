using Newtonsoft.Json.Linq;

public class JenkinsService
{
    private readonly IHttpClientFactory _factory;

    public JenkinsService(IHttpClientFactory factory)
    {
        _factory = factory;
    }

    public async Task<List<JenkinsBuild>> GetBuildsAsync(string jobName)
    {
        var client = _factory.CreateClient("Jenkins");

        var json = await client.GetStringAsync(
            $"/job/{jobName}/api/json?tree=builds[number,result,timestamp,url]"
        );

        var root = JObject.Parse(json);

        return root["builds"]
            .Select(b => new JenkinsBuild
            {
                Number = (int)b["number"],
                Result = (string)b["result"],
                Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(
                    (long)b["timestamp"]).DateTime,
                Url = (string)b["url"]
            })
            .OrderByDescending(b => b.Number)
            .ToList();
    }

    public async Task<List<string>> GetJobNamesAsync()
    {
        var client = _factory.CreateClient("Jenkins");

        var json = await client.GetStringAsync(
            "/api/json?tree=jobs[name]"
        );

        var root = JObject.Parse(json);

        return root["jobs"]
            .Select(j => j["name"].ToString())
            .ToList();
    }
}

public class JenkinsBuild
{
    public int Number { get; set; }
    public string Result { get; set; }
    public DateTime Timestamp { get; set; }
    public string Url { get; set; }
}
