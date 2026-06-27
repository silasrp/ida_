using Elastic.Clients.Elasticsearch;
using IDA.LogAggregator.Api.Hubs;
using IDA.LogAggregator.Api.Services;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR(o => o.EnableDetailedErrors = true);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 104857600; // 100 MB
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(2);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(2);
});
//var elasticUrl = builder.Configuration["Elastic:Url"] ?? "http://localhost:9200";
//var settings = new ElasticsearchClientSettings(new Uri(elasticUrl)).DisableDirectStreaming();
//builder.Services.AddSingleton(new ElasticsearchClient(settings));

//builder.Services.AddSingleton<ILogSearchService, ElasticLogSearchService>();
builder.Services.AddHttpClient<ElasticsearchService>();
builder.Services.AddSingleton<ConnectionFilterStore>();
builder.Services.AddSingleton<LiveRingBuffer>();
// ✅ Background worker
builder.Services.AddHostedService<LogStreamingWorker>();
//builder.Services.AddHostedService<KafkaLiveConsumerService>();

//builder.Services.AddCors(o => o.AddPolicy("dev", p => p
//  .AllowAnyHeader().AllowAnyMethod().AllowCredentials().SetIsOriginAllowed(_ => true)));

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5173") // Replace with your client URL
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseCors();

app.MapControllers();
//app.MapHub<LogStreamHub>("/hubs/logstream");
app.UseRouting();

app.UseEndpoints(endpoints =>
{
    endpoints.MapHub<LogStreamHub>("/hubs/logstream"); // Map the SignalR hub
});
// Configure Kestrel to listen on the specified URL and port
//app.Urls.Add("http://bostrading16d:5244");
//app.Urls.Add("http://localhost:5244");
//app.Urls.Add("http://localhost:7244");
app.Run();

