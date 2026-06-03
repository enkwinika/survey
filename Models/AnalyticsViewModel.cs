using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class AnalyticsViewModel
    {
        public int SurveyId { get; set; }
        public string SurveyTitle { get; set; }
        public string Description { get; set; }
        public DateTime ValidFrom { get; set; }
        public DateTime ValidTo { get; set; }
        public int TotalRecipients { get; set; }
        public int TotalResponses { get; set; }
        public decimal CompletionRate { get; set; }
        public List<QuestionAnalytics> Questions { get; set; }
    }
}