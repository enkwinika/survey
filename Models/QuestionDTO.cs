using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class QuestionDTO
    {
        public int id { get; set; }
        public int survey_id { get; set; }
        public string question_text { get; set; }
        public string question_type { get; set; }
        public bool is_required { get; set; }
        public DateTime created_at { get; set; }
        public List<string> options { get; set; }

        // Formatted properties for JavaScript
        public string text => question_text;
        public string type => question_type;
        public bool required => is_required;
    }
}