using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class RecipientAnalyticsDTO
    {
        public int id { get; set; }
        public string name { get; set; }
        public string email { get; set; }
        public DateTime? sentAt { get; set; }
        public bool completed { get; set; }
        public DateTime? completedAt { get; set; }
    }
}