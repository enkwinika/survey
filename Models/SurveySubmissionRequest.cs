using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class SurveySubmissionRequest
    {
        public string Token { get; set; }
        public Dictionary<string, string> Answers { get; set; }
    }
}