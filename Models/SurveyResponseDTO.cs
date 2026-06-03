using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class SurveyResponseDTO
    {
        public int id { get; set; }
        public int recipientId { get; set; }
        public int surveyId { get; set; }
        public Dictionary<string, string> answers { get; set; }
        public DateTime? submittedAt { get; set; }
    }
}