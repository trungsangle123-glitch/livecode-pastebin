using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static NobelLaureatesPastebin.Program;

namespace ConsoleApp1
{
    public class Prize
    {
        public string year { get; set; }
        public string category { get; set; }
        public string overallMotivation { get; set; }
        public List<Laureate> laureates { get; set; }
    }
}
