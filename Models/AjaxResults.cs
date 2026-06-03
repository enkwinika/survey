using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class AjaxResults
    {
        public string code { get; set; }
        public int sentCount { get; set; }
        public string title { get; set; }
        public string message { get; set; }
        public string email { get; set; }
        public string surveyId { get; set; }
        public SurveyDTO survey { get; set; }
        public List<SurveyListDTO> surveys { get; set; }
        public List<RecipientDTO> recipients { get; set; }
        public List<RecipientAnalyticsDTO> recipientsAnalytics { get; set; }
        public dynamic responses { get; set; }
        public dynamic analytics { get; set; }
        public bool alreadyCompleted { get; set; }  // NEW
        public DateTime? completedAt { get; set; }
    }
}