using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace IDAEsDummyDataGenerator.Models
{
    public class LogConfig
    {
        public int WorkstationCount { get; set; }
        public int LogsPerWorkstation { get; set; }
        // New configurable range: if both Min and Max are present and >0,
        // the generator will choose a random number between them for each workstation.
        public int LogsPerWorkstationMin { get; set; }
        public int LogsPerWorkstationMax { get; set; }
        public int TimeWindowMinutes { get; set; }

        // ✅ NEW: Configure severity mode
        public string SeverityMode { get; set; } = "mixed";  // "mixed" or "critical"
    }
}
