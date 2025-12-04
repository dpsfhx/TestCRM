var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------
// REQUIRED FOR IHttpClientFactory (fixes your InvalidOperationException)
// ---------------------------------------------------------------------
builder.Services.AddHttpClient();

// ---------------------------------------------------------------------
// Register Jenkins HttpClient (values come from appsettings.json)
// ---------------------------------------------------------------------
builder.Services.AddHttpClient("Jenkins", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();

    string baseUrl = config["Jenkins:BaseUrl"] ?? "https://jenkins.fhx.co.nz";
    string creds = config["Jenkins:Credentials"]
                   ?? "admin:11110d33c8421b09385dd274fecab140d2";

    client.BaseAddress = new Uri(baseUrl);

    var base64 = Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes(creds));
    client.DefaultRequestHeaders.Authorization =
        new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", base64);
});

builder.Services.AddHttpClient("SonarQube", client =>
{
    client.BaseAddress = new Uri("https://sonarqube.fhx.co.nz/api/");
});

builder.Services.AddScoped<JenkinsService>();


// ---------------------------------------------------------------------
// Razor Pages + MVC (Dennis requires Controllers + Razor Pages)
// ---------------------------------------------------------------------
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();



var app = builder.Build();

// ---------------------------------------------------------------------
// Mount the app under /system (Dennis requirement)
// ---------------------------------------------------------------------
app.UsePathBase("/system");
app.Use((context, next) =>
{
    context.Request.PathBase = "/system";
    return next();
});

// ---------------------------------------------------------------------
// Middleware pipeline
// ---------------------------------------------------------------------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}


app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// (Later you will add OIDC auth here)
app.UseAuthorization();

// ---------------------------------------------------------------------
// Map Routes
// ---------------------------------------------------------------------
app.MapControllers();   // <-- Required for JenkinsController
app.MapRazorPages();

app.Run();
