using Elastic.Clients.Elasticsearch;
using IDA.AIProcessed.Log.Api.Hubs;
using IDA.AIProcessed.Log.Api.Services;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = WindowsServiceHelpers.IsWindowsService()
        ? AppContext.BaseDirectory
        : default
});


/* =========================================================
 * ✅ WINDOWS SERVICE SUPPORT
 * ========================================================= */
builder.Host.UseWindowsService();

// ✅ Configure Serilog from appsettings.json
builder.Host.UseSerilog((ctx, lc) =>
{
    lc.ReadFrom.Configuration(ctx.Configuration);
});

/* =========================================================
 * ✅ LOAD CONFIGURATION (appsettings.json automatically)
 * ========================================================= */
// ASP.NET Core automatically loads:
// appsettings.json
// appsettings.{Environment}.json
// Environment variables
// (No extra code needed)

/* =========================================================
 * ✅ CONTROLLERS & SIGNALR
 * ========================================================= */
builder.Services.AddControllers();
builder.Services.AddSignalR();

/* =========================================================
 * ✅ CORS (FROM CONFIG)
 * ========================================================= */
builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRCors", policy =>
    {
        var origins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>();

        policy
            .WithOrigins(origins ?? Array.Empty<string>())
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

/* =========================================================
 * ✅ ELASTICSEARCH CLIENTS (FROM CONFIG)
 * ========================================================= */

// HttpClient for BackgroundService
builder.Services.AddHttpClient("elasticsearch", client =>
{
    var esUrl = builder.Configuration["Elasticsearch:Url"];
    client.BaseAddress = new Uri(esUrl!);
});

// Elasticsearch v8 client for controllers
builder.Services.AddSingleton(sp =>
{
    var esUrl = builder.Configuration["Elasticsearch:Url"];

    var settings = new ElasticsearchClientSettings(new Uri(esUrl!));
    return new ElasticsearchClient(settings);
});

/* =========================================================
 * ✅ BACKGROUND WATCHER
 * ========================================================= */
builder.Services.AddHostedService<ElasticsearchWatcher>();

/* =========================================================
 * ✅ SWAGGER
 * ========================================================= */
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

/* =========================================================
 * ✅ SWAGGER ONLY IN DEVELOPMENT
 * ========================================================= */
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

/* =========================================================
 * ✅ NO HTTPS (BY DESIGN)
 * ========================================================= */
// Do NOT enable HTTPS redirection
// app.UseHttpsRedirection();

app.UseAuthorization();
app.UseCors("SignalRCors");

app.UseDefaultFiles();   // serves index.html
app.UseStaticFiles();    // serves assets

app.MapControllers();
app.MapHub<LogsHub>("/hubs/logs");

/* =========================================================
 * ✅ URLS FROM CONFIG
 * ========================================================= */
var urls = builder.Configuration
    .GetSection("Kestrel:Urls")
    .Get<string[]>();

if (urls != null && urls.Length > 0)
{
    foreach (var url in urls)
        app.Urls.Add(url);
}

app.Run();


//using Elastic.Clients.Elasticsearch;
//using Elastic.Clients.Elasticsearch.Xpack;
//using IDA.AIProcessed.Log.Api.Hubs;
//using IDA.AIProcessed.Log.Api.Services;
//using System.Xml.Linq;


//var builder = WebApplication.CreateBuilder(args);

//builder.Services.AddControllers();


//builder.Services.AddCors(options =>
//{
//    options.AddPolicy("SignalRCors", policy =>
//    {
//        policy
//            .WithOrigins(
//                "http://localhost:5173",   // Vite dev
//                "http://localhost:3000"    // CRA (optional)
//            )
//            .AllowAnyHeader()
//            .AllowAnyMethod()
//            .AllowCredentials();
//    });
//});

//builder.Services.AddHttpClient();
//builder.Services.AddHttpClient("elasticsearch", client =>
//{
//    client.BaseAddress = new Uri("http://168.66.122.128:9200/");
//});

//// Elasticsearch v8 client (for controllers)
//builder.Services.AddSingleton(sp =>
//{
//    var settings = new ElasticsearchClientSettings(
//        new Uri("http://168.66.122.128:9200")
//    );

//    return new ElasticsearchClient(settings);
//});

//// Background service
//builder.Services.AddHostedService<ElasticsearchWatcher>();

//builder.Services.AddSignalR();

//// Background watcher for ES
////builder.Services.AddHostedService<IDA.AIProcessed.Log.Api.Services.ElasticsearchWatcher>();
//// ✅ Add Swagger
//builder.Services.AddEndpointsApiExplorer();
//builder.Services.AddSwaggerGen();

//var app = builder.Build();
//// ✅ Enable Swagger ONLY in Development
//if (app.Environment.IsDevelopment())
//{
//    app.UseSwagger();
//    app.UseSwaggerUI();
//}
//app.UseHttpsRedirection();

//app.UseAuthorization();
//app.UseCors("SignalRCors");
//app.MapControllers();
//app.MapHub<LogsHub>("/hubs/logs");

//app.Run();

