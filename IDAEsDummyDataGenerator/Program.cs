// See https://aka.ms/new-console-template for more information
using IDAEsDummyDataGenerator.Models;
using IDAEsDummyDataGenerator.Services;
using Microsoft.Extensions.Configuration;


class Program
{
    static async Task Main()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        var esUrl = config["Elasticsearch:Url"];
        var index = config["Elasticsearch:Index"];

        var logConfig = config.GetSection("LogGeneration").Get<LogConfig>();

        // ✅ Initialize generator with severity mode from config
        var generator = new LogGenerator(logConfig.SeverityMode);
        var esService = new ElasticsearchService(esUrl, index);

        Console.WriteLine("╔═══════════════════════════════════════════╗");
        Console.WriteLine("║     IDA Dummy Data Generator v2.0        ║");
        Console.WriteLine("║     Current Mode: " + logConfig.SeverityMode.ToUpper().PadRight(22) + "║");
        Console.WriteLine("╚═══════════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine("Select option:");
        Console.WriteLine("1 → Insert logs (" + logConfig.SeverityMode + " mode)");
        Console.WriteLine("2 → Delete only dummy logs");
        Console.WriteLine("3 → Switch to CRITICAL mode and insert");
        Console.WriteLine("4 → Switch to MIXED mode and insert");
        Console.WriteLine();

        var input = Console.ReadLine();

        if (input == "2")
        {
            await esService.DeleteDummyLogsAsync();
            Console.WriteLine("✅ Dummy logs deleted successfully.");
            return;
        }

        if (input == "3")
        {
            logConfig.SeverityMode = "critical";
            generator = new LogGenerator("critical");
            Console.WriteLine("✅ Switched to CRITICAL mode");
            Console.WriteLine();
        }

        if (input == "4")
        {
            logConfig.SeverityMode = "mixed";
            generator = new LogGenerator("mixed");
            Console.WriteLine("✅ Switched to MIXED mode");
            Console.WriteLine();
        }

        if (input != "1" && input != "3" && input != "4")
        {
            Console.WriteLine("❌ Invalid option");
            return;
        }

        // ✅ INSERT LOGS
        var workstations = generator.GenerateWorkstations(logConfig.WorkstationCount);
        var logs = new List<AiProcessedLog>();
        var rng = new Random();

        int minPerWs = logConfig.LogsPerWorkstationMin > 0 ? logConfig.LogsPerWorkstationMin : logConfig.LogsPerWorkstation;
        int maxPerWs = logConfig.LogsPerWorkstationMax > 0 ? logConfig.LogsPerWorkstationMax : logConfig.LogsPerWorkstation;
        if (maxPerWs < minPerWs) maxPerWs = minPerWs;

        Console.WriteLine($"📊 Generating logs in {logConfig.SeverityMode} mode...");
        Console.WriteLine();

        foreach (var ws in workstations)
        {
            int countForWs = (minPerWs == maxPerWs)
                ? minPerWs
                : rng.Next(minPerWs, maxPerWs + 1);

            Console.WriteLine($"   📝 Generating {countForWs} logs for {ws}...");

            for (int i = 0; i < countForWs; i++)
            {
                logs.Add(generator.GenerateLog(ws, logConfig.TimeWindowMinutes));
            }
        }

        Console.WriteLine();
        Console.WriteLine($"✅ Generated {logs.Count} logs in {logConfig.SeverityMode} mode");
        Console.WriteLine("📤 Inserting into Elasticsearch...");

        await esService.BulkInsertAsync(logs);

        Console.WriteLine("✅ Data inserted successfully.");
        Console.WriteLine();
        Console.WriteLine($"📊 Summary:");
        Console.WriteLine($"   • Mode: {logConfig.SeverityMode}");
        Console.WriteLine($"   • Total logs: {logs.Count}");
        Console.WriteLine($"   • Workstations: {workstations.Count}");
    }
}
//class Program
//{
//    static async Task Main()
//    {
//        var config = new ConfigurationBuilder()
//    .SetBasePath(AppContext.BaseDirectory)   // ✅ important
//    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
//    .Build();

//        var esUrl = config["Elasticsearch:Url"];
//        var index = config["Elasticsearch:Index"];

//        var logConfig = config.GetSection("LogGeneration").Get<LogConfig>();

//        var generator = new LogGenerator();
//        var esService = new ElasticsearchService(esUrl, index);

//        Console.WriteLine("Select option:");
//        Console.WriteLine("1 → Insert logs");
//        //Console.WriteLine("2 → Delete ALL logs");
//        //Console.WriteLine("3 → Delete last N minutes logs");
//        Console.WriteLine("2 → Delete only dummy logs");


//        var input = Console.ReadLine();

//        //if (input == "2")
//        //{
//        //    await esService.DeleteAllAsync();
//        //    return;
//        //}

//        //if (input == "3")
//        //{
//        //    Console.Write("Enter minutes: ");
//        //    int minutes = int.Parse(Console.ReadLine());

//        //    await esService.DeleteByTimeRangeAsync(minutes);
//        //    return;
//        //}
//        if (input == "2")
//        {
//            await esService.DeleteDummyLogsAsync();
//            return;
//        }

//        // ✅ INSERT DEFAULT
//        var workstations = generator.GenerateWorkstations(logConfig.WorkstationCount);

//        var logs = new List<AiProcessedLog>();

//        var rng = new Random();

//        // Determine min/max per-workstation from config (backwards compatible)
//        int minPerWs = logConfig.LogsPerWorkstationMin > 0 ? logConfig.LogsPerWorkstationMin : logConfig.LogsPerWorkstation;
//        int maxPerWs = logConfig.LogsPerWorkstationMax > 0 ? logConfig.LogsPerWorkstationMax : logConfig.LogsPerWorkstation;
//        if (maxPerWs < minPerWs) maxPerWs = minPerWs;

//        foreach (var ws in workstations)
//        {
//            // pick a random number of logs for this workstation within configured bounds
//            int countForWs = (minPerWs == maxPerWs)
//                ? minPerWs
//                : rng.Next(minPerWs, maxPerWs + 1); // inclusive upper bound

//            Console.WriteLine($"Generating {countForWs} logs for {ws}...");

//            for (int i = 0; i < countForWs; i++)
//            {
//                logs.Add(generator.GenerateLog(ws, logConfig.TimeWindowMinutes));
//            }
//        }

//        Console.WriteLine($"✅ Generated {logs.Count} logs...");

//        await esService.BulkInsertAsync(logs);

//        Console.WriteLine("✅ Data inserted successfully.");
//    }
//}

