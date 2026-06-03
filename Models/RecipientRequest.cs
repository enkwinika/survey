using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class RecipientRequest
    {
        public int SurveyId { get; set; }
        public List<RecipientItem> Recipients { get; set; }
    }
}