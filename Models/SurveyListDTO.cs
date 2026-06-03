using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class SurveyListDTO
    {
        public int id { get; set; }
        public string title { get; set; }
        public string description { get; set; }
        public DateTime valid_from { get; set; }
        public DateTime valid_to { get; set; }
        public int status { get; set; }
        public DateTime created_at { get; set; }
        public int questionCount { get; set; }
        public int recipientCount { get; set; }
        public int responseCount { get; set; }

        // Formatted properties for JavaScript
        public string validFrom => valid_from.ToString("yyyy-MM-dd");
        public string validTo => valid_to.ToString("yyyy-MM-dd");
    }
}