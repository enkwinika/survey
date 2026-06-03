using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace survey.Models
{
    public class RecipientDTO
    {
        public int id { get; set; }
        public int survey_id { get; set; }
        public string title { get; set; }
        public string recipient_email { get; set; }
        public string recipient_name { get; set; }
        public DateTime? sent_at { get; set; }
        public bool completed { get; set; }
        public DateTime? completed_at { get; set; }
        public DateTime created_at { get; set; }

        // Formatted properties
        public string email => recipient_email;
        public string name => recipient_name;
        public string status => completed ? "Completed" : (sent_at.HasValue ? "Sent" : "Pending");
    }
}