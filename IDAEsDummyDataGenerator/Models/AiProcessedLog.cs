using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace IDAEsDummyDataGenerator.Models
{
    public class AiProcessedLog
    {
        public string id { get; set; }
        public string workstation { get; set; }
        public DateTime log_datetime { get; set; }
        public string message { get; set; }
        public string enviornment { get; set; }
        public AiAnalysis ai_analysis { get; set; }
    }

    public class AiAnalysis
    {
        public string severity { get; set; }
        public string category { get; set; }
        public DateTime processed_datetime { get; set; }
        public object gpt_enrichment { get; set; }
    }
}
