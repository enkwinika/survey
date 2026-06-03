using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class RecipientViewModel
    {
        public int SurveyId { get; set; }
        public string SurveyTitle { get; set; }
        public DateTime ValidFrom { get; set; }
        public DateTime ValidTo { get; set; }
    }
}