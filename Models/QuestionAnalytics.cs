using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class QuestionAnalytics
    {
        public int QuestionId { get; set; }
        public string QuestionText { get; set; }
        public string QuestionType { get; set; }
        public int ResponseCount { get; set; }
        public List<AnswerStatistic> Answers { get; set; }
    }
}