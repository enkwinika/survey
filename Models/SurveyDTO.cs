using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class SurveyDTO
    {
        public int id { get; set; }
        public string title { get; set; }
        public string description { get; set; }
        public DateTime valid_from { get; set; }
        public DateTime valid_to { get; set; }
        public int status { get; set; }
        public DateTime created_at { get; set; }
        public List<QuestionDTO> questions { get; set; }

        // Formatted properties for JavaScript
        public string validFrom => valid_from.ToString("yyyy-MM-dd");
        public string validTo => valid_to.ToString("yyyy-MM-dd");
    }
}